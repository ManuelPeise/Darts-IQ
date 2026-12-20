import { useCallback, useEffect, useRef, useState } from 'react'
import { gameApi } from '@/api/game'
import type { GameStateDto } from '@/api/types'
import { CallerQueue } from './caller'

const STORAGE_KEY = 'darts-iq.caller'
/** Letzte gesprochene Ansage; übersteht das Neuladen, damit nichts doppelt kommt. */
const CURSOR_KEY = 'darts-iq.caller-cursor'
/** Manche Browser melden das Ende einer Ansage nicht – dann geht es nach dieser Zeit weiter. */
const MAX_SPEECH_MS = 8_000

function read(key: string) {
  try {
    return localStorage.getItem(key)
  } catch {
    return null
  }
}

function write(key: string, value: string) {
  try {
    localStorage.setItem(key, value)
  } catch {
    // ohne Speicher gilt der Wert nur bis zum Neuladen
  }
}

function readCursor(gameId: number) {
  const [id, sequence] = (read(CURSOR_KEY) ?? '').split(':').map(Number)
  return id === gameId && Number.isFinite(sequence) ? sequence : null
}

/** Britische Stimme bevorzugen (klassischer Caller), sonst irgendeine englische. */
function pickVoice(): SpeechSynthesisVoice | undefined {
  const voices = window.speechSynthesis.getVoices()
  return voices.find((v) => v.lang === 'en-GB') ?? voices.find((v) => v.lang.startsWith('en'))
}

function speak(text: string, done: () => void) {
  const voice = pickVoice()
  const utterance = new SpeechSynthesisUtterance(text)
  utterance.lang = voice?.lang ?? 'en-GB'
  if (voice) utterance.voice = voice
  utterance.rate = 0.95
  let finished = false
  const finish = () => {
    if (finished) return
    finished = true
    window.clearTimeout(timer)
    done()
  }
  const timer = window.setTimeout(finish, MAX_SPEECH_MS)
  utterance.onend = finish
  utterance.onerror = finish
  window.speechSynthesis.speak(utterance)
}

export const callerSupported = typeof window !== 'undefined' && 'speechSynthesis' in window

/**
 * Caller der Web-App: holt die Ansagen des Backends und spricht sie der Reihe nach (Web Speech API, keine externen Dienste).
 * Im Kamera-Spiel (inputMode Automatic) bleibt er still, dort sagt die App an. Ein/aus wird pro Gerät gespeichert.
 */
export function useCaller(state: GameStateDto | undefined, active: boolean) {
  const [enabled, setEnabled] = useState(() => read(STORAGE_KEY) !== 'off')
  const [queue] = useState(() => new CallerQueue(speak, () => callerSupported && window.speechSynthesis.cancel()))
  // Abrufe nacheinander: Jeder beginnt dort, wo der vorige aufgehört hat.
  const fetching = useRef<Promise<void>>(Promise.resolve())

  const gameId = state?.gameId
  const count = state?.announcementCount ?? 0
  const speaks = active && callerSupported && state?.inputMode === 'Manual'

  // Anderes Spiel, Kamera übernimmt oder Seite verlassen: nichts mehr nachsagen.
  useEffect(() => (speaks ? () => queue.clear() : undefined), [queue, gameId, speaks])

  useEffect(() => {
    if (!speaks || gameId === undefined) return
    if (!enabled) {
      write(CURSOR_KEY, `${gameId}:${count}`)
      return
    }
    let current = true
    let cursor = readCursor(gameId)
    fetching.current = fetching.current.then(async () => {
      cursor = readCursor(gameId) ?? cursor ?? 0
      if (!current || cursor >= count) return
      try {
        // Zu alte Ansagen lässt der Server weg.
        const result = await gameApi.announcements(gameId, cursor)
        if (!current) return
        write(CURSOR_KEY, `${gameId}:${result.cursor}`)
        queue.add(result.items)
      } catch {
        // Beim nächsten Stand erneut – eine ausgefallene Ansage hält das Spiel nicht auf.
      }
    })
    return () => {
      current = false
    }
  }, [queue, gameId, count, speaks, enabled])

  const toggle = () => {
    const next = !enabled
    setEnabled(next)
    if (!next) queue.clear()
    write(STORAGE_KEY, next ? 'on' : 'off')
  }

  /** Erfüllt, sobald alle Ansagen zum aktuellen Stand abgeholt und gesprochen sind. */
  const idle = useCallback(() => fetching.current.then(() => queue.idle()), [queue])

  return { enabled, toggle, idle, speaks: speaks && enabled }
}
