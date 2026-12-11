/**
 * "Ask the floor": sends an operator's question, plus this phone's jam log, to the MachineIQ
 * backend (POST /api/floor/ask). The backend searches the floor guide and manuals and, when AI
 * is switched on, writes the answer.
 *
 * With no backend set (VITE_API_URL empty, like the GitHub Pages demo) or no signal, it answers
 * on the phone instead: the closest floor guide section plus what has fixed this jam here.
 */
import { JAM_GUIDE, MACHINES } from './machineGuide'

const API = (import.meta.env?.VITE_API_URL || '').replace(/\/$/, '')
const DAY = 86400000
const STOP = new Set(['the', 'and', 'for', 'what', 'why', 'how', 'should', 'check', 'is', 'it', 'my', 'on', 'of', 'to', 'in', 'a', 'an', 'do', 'does', 'can', 'with', 'this', 'that', 'keeps', 'i', 'we', 'again', 'coming', 'back', 'machine'])
const words = (s) => (s.toLowerCase().match(/[a-z0-9]+/g) || []).filter((w) => w.length > 1 && !STOP.has(w))
const typeOf = Object.fromEntries(MACHINES.map((m) => [m.id, m.type]))

/** The log entries worth sending: last 30 days, only machine / problem / fix / time (no names). */
export function logForAsk(log, now = Date.now()) {
  return log
    .filter((e) => e.at >= now - 30 * DAY && e.problem)
    .slice(-2000)
    .map(({ machine, problem, fix, secs, at }) => ({ machine, problem, fix: fix || null, secs: secs || 0, at }))
}

export async function askFloor({ question, machineId, problem, log }) {
  const history = logForAsk(log)
  if (API) {
    try {
      const ctrl = new AbortController()
      const t = setTimeout(() => ctrl.abort(), 30000)
      const res = await fetch(`${API}/api/floor/ask`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ question, machineId: machineId || null, problem: problem || null, history }),
        signal: ctrl.signal,
      })
      clearTimeout(t)
      if (res.ok) return await res.json()
    } catch { /* no signal or server down: answer on the phone */ }
  }
  return localAnswer({ question, machineId, problem, history })
}

/** Which guide sections best match the question (and the problem already picked, if any). */
export function matchGuide(question, problem, machineId) {
  const q = words(question)
  const type = machineId ? typeOf[machineId] : null
  return Object.entries(JAM_GUIDE)
    .map(([name, g]) => {
      const title = new Set(words(name))
      const body = new Set(words([g.where, ...g.quick, ...g.repeat.flatMap((r) => [r.cause, r.fix])].join(' ')))
      let score = q.reduce((s, w) => s + (title.has(w) ? 3 : body.has(w) ? 1 : 0), 0)
      if (name === problem) score += 5
      if (type === 'Inkjet' && ['Camera read fail', 'Bad print / smear', 'Nozzle clog', 'Low ink'].includes(name)) score += 1
      return { name, g, score }
    })
    .filter((m) => m.score > 0)
    .sort((a, b) => b.score - a.score)
}

/** What fixed this jam on this floor in the last 30 days, most used first. */
export function fixesThatWorked(history, problem, machineId) {
  const rows = history.filter((e) => e.problem === problem && e.fix)
  const count = (list) => Object.entries(list.reduce((a, e) => { a[e.fix] = (a[e.fix] || 0) + 1; return a }, {}))
    .sort((a, b) => b[1] - a[1]).slice(0, 3)
  return {
    machine: machineId ? count(rows.filter((e) => e.machine === machineId)) : [],
    floor: count(rows),
    times: history.filter((e) => e.problem === problem && (!machineId || e.machine === machineId)).length,
  }
}

export function localAnswer({ question, machineId, problem, history }) {
  const best = matchGuide(question, problem, machineId)[0]
  if (!best) {
    return {
      mode: 'phone',
      answer: "I couldn't match that to a jam in the floor guide. Try naming the jam (front table, envelope, doubles, camera read fail) or pick the machine first.",
      sources: [],
    }
  }
  const { name, g } = best
  const lines = [`**${name}**`, g.where, '', 'Quick fix:', ...g.quick.map((s, i) => `${i + 1}. ${s}`),
    '', 'Keeps coming back? Check:', ...g.repeat.map((r, i) => `${i + 1}. ${r.cause}: ${r.fix}`)]
  const f = fixesThatWorked(history, name, machineId)
  const list = f.machine.length ? f.machine : f.floor
  if (list.length) {
    lines.push('', `**What fixed it ${f.machine.length ? `on ${machineId}` : 'on this floor'} (last 30 days)**`,
      ...list.map(([fix, n]) => `- ${fix} (${n}×)`))
  }
  return { mode: 'phone', answer: lines.join('\n'), sources: [{ source: 'Floor jam guide', heading: name }] }
}
