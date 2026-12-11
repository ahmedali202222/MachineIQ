import { useState } from 'react'
import { askFloor } from './ask'

const MODE = {
  ai: 'AI answer from the floor guide, manuals and your jam log',
  search: 'Search mode: floor guide sections and your jam log (AI is off on the server)',
  phone: 'Answered on this phone from the floor guide and your jam log',
}

/** Renders the answer text: numbered / dashed lines as lists, **bold** as bold. No HTML injection. */
function AnswerText({ text }) {
  const bold = (s) => s.split(/(\*\*[^*]+\*\*)/g).map((part, i) =>
    part.startsWith('**') && part.endsWith('**') ? <strong key={i}>{part.slice(2, -2)}</strong> : part)
  return (
    <div className="ask-answer">
      {text.split('\n').map((line, i) => {
        if (!line.trim()) return <br key={i} />
        const list = line.match(/^\s*(\d+\.|-)\s+(.*)$/)
        return list
          ? <p key={i} className="ask-li"><span>{list[1] === '-' ? '•' : list[1]}</span> {bold(list[2])}</p>
          : <p key={i}>{bold(line)}</p>
      })}
    </div>
  )
}

export default function AskView({ machineId, problem, log, onBack }) {
  const [question, setQuestion] = useState(problem ? `${problem} on ${machineId}. What should I try?` : '')
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState(null)

  const submit = async (e) => {
    e.preventDefault()
    const q = question.trim()
    if (!q || busy) return
    setBusy(true)
    setResult(null)
    try {
      setResult(await askFloor({ question: q.slice(0, 500), machineId, problem, log }))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <button className="helper-back" onClick={onBack}>← Back</button>
      <h2 className="helper-q">Ask about a jam{machineId ? ` on ${machineId}` : ''}</h2>
      <form className="ask-form" onSubmit={submit}>
        <textarea
          rows={3}
          maxLength={500}
          placeholder="e.g. FM-04 keeps double-feeding on the glossy job"
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
        />
        <button className="helper-done" type="submit" disabled={busy || !question.trim()}>
          {busy ? 'Thinking…' : 'Ask'}
        </button>
      </form>
      {result && (
        <section className="helper-steps">
          <AnswerText text={result.answer} />
          {result.sources?.length > 0 && (
            <p className="muted small">From: {result.sources.map((s) => `${s.source} › ${s.heading}`).join(' · ')}</p>
          )}
          <p className="muted small">{MODE[result.mode] || ''}</p>
        </section>
      )}
      <p className="muted small">Only machine, jam, fix and time from this phone's log are sent. No names.</p>
    </>
  )
}
