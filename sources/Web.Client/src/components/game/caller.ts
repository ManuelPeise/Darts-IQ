import type { AnnouncementDto } from '@/api/types'

/**
 * Warteschlange des Callers: spricht nacheinander, nie gleichzeitig. Was gesagt wird, entscheidet allein das Backend
 * (AnnouncementBuilder); hier fallen nur überholte Spieleraufrufe weg, wenn z. B. ein Bot schneller wirft als gesprochen wird.
 */
export class CallerQueue {
  private waiting: AnnouncementDto[] = []
  private speaking = false
  /** Ältere Rückmeldungen nach clear() ignorieren. */
  private run = 0

  /** speak ruft done auf, sobald der Text zu Ende gesprochen ist. */
  constructor(private readonly speak: (text: string, done: () => void) => void, private readonly cancel: () => void) {}

  add(items: AnnouncementDto[]) {
    this.waiting.push(...items)
    this.next()
  }

  clear() {
    this.run++
    this.waiting = []
    this.speaking = false
    this.cancel()
  }

  private next() {
    if (this.speaking) return
    while (this.waiting.length > 1 && this.waiting[0].kind === 'PlayerCall') this.waiting.shift()
    const item = this.waiting.shift()
    if (!item) return
    this.speaking = true
    const run = this.run
    this.speak(item.text, () => {
      if (run !== this.run) return
      this.speaking = false
      this.next()
    })
  }
}
