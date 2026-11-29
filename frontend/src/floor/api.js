/**
 * Optional link from the Jam helper to the MachineIQ Jam API (api-dotnet/).
 *
 * Off unless the site is built with VITE_JAM_API_URL set, e.g.
 *   VITE_JAM_API_URL=https://machineiq-api.azurewebsites.net npm run build:demo
 * With it on, every "Fixed it" is also sent to the API so the whole crew shares one log.
 * The phone keeps its own copy either way, so the helper still works with no signal.
 */
const BASE = (import.meta.env.VITE_JAM_API_URL || '').replace(/\/$/, '')

export const apiEnabled = Boolean(BASE)

/** Send one cleared jam. Never throws: a failed send must not get in the operator's way. */
export async function sendJam({ machine, problem, secs, fix, at }) {
  if (!BASE) return null
  try {
    const res = await fetch(`${BASE}/api/jams`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        machineId: machine,
        problem,
        durationSeconds: secs,
        fixUsed: fix || null,
        occurredAt: new Date(at).toISOString(),
      }),
    })
    return res.ok ? await res.json() : null
  } catch {
    return null
  }
}
