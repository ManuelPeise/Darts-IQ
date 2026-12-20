import { useEffect, useRef, useState } from 'react'
import type { GameStateDto } from '@/api/types'
import { callerLines } from './caller'

const STORAGE_KEY = 'darts-iq.caller'

function readEnabled() {
  try {
    return localStorage.getItem(STORAGE_KEY) !== 'off'
  } catch {
    return true
  }
}

/** Britische Stimme bevorzugen (klassischer Caller), sonst irgendeine englische. */
function pickVoice(): SpeechSynthesisVoice | undefined {
  const voices = window.speechSynthesis.getVoices()
  return voices.find((v) => v.lang === 'en-GB') ?? voices.find((v) => v.lang.startsWith('en'))
}

export const callerSupported = typeof window !== 'undefined' && 'speechSynthesis' in window

/**
 * Caller für die Spielansicht: sagt nach jeder abgeschlossenen Aufnahme Punkte, Rest und Leg-/Spielgewinn an.
 * Nutzt die Sprachausgabe des Geräts (Web Speech API, keine externen Dienste). Ein/aus wird pro Gerät gespeichert.
 * @param paused Aufnahme der Kamera noch nicht bestätigt: erst nach dem Ziehen ansagen, sonst wäre eine Korrektur schon verkündet.
 */
export function useCaller(state: GameStateDto | undefined, active: boolean, paused = false) {
  const [enabled, setEnabled] = useState(readEnabled)
  const previous = useRef<GameStateDto | undefined>(undefined)

  useEffect(() => {
    if (paused) return
    const prev = previous.current
    previous.current = state
    if (!state || !active || !enabled || !callerSupported) return

    const lines = callerLines(prev, state)
    if (lines.length === 0) return
    const voice = pickVoice()
    for (const line of lines) {
      const utterance = new SpeechSynthesisUtterance(line)
      utterance.lang = voice?.lang ?? 'en-GB'
      if (voice) utterance.voice = voice
      utterance.rate = 0.95
      window.speechSynthesis.speak(utterance)
    }
  }, [state, active, enabled, paused])

  // Beim Verlassen der Spielansicht nichts mehr nachsagen.
  useEffect(() => () => {
    if (callerSupported) window.speechSynthesis.cancel()
  }, [])

  const toggle = () => {
    const next = !enabled
    setEnabled(next)
    if (!next && callerSupported) window.speechSynthesis.cancel()
    try {
      localStorage.setItem(STORAGE_KEY, next ? 'on' : 'off')
    } catch {
      // ohne Speicher gilt die Wahl nur bis zum Neuladen
    }
  }

  return { enabled, toggle }
}
