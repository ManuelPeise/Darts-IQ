package de.dartsiq.dartvision.audio

import de.dartsiq.dartvision.connection.Announcement

/**
 * Spricht Ansagen nacheinander, nie gleichzeitig. Was gesagt wird, entscheidet allein das Backend; hier fallen nur überholte
 * Spieleraufrufe weg, wenn z. B. ein Bot schneller wirft, als gesprochen wird. Gegenstück in der Web-App: caller.ts.
 * Nur von einem Thread verwenden.
 */
class AnnouncementQueue(
    /** Ruft den zweiten Parameter auf, sobald die Ansage zu Ende ist. */
    private val speak: (Announcement, () -> Unit) -> Unit,
) {
    private val waiting = ArrayDeque<Announcement>()
    private var speaking = false

    /** Rückmeldungen von vor [clear] gelten nicht mehr. */
    private var run = 0

    fun add(items: List<Announcement>) {
        waiting += items
        next()
    }

    /** Laufendes zu Ende sprechen, Wartendes verwerfen. */
    fun dropWaiting() = waiting.clear()

    /** Nach dem Abbruch der laufenden Ansage. */
    fun clear() {
        run++
        waiting.clear()
        speaking = false
    }

    private fun next() {
        if (speaking) return
        while (waiting.size > 1 && waiting.first().isPlayerCall) waiting.removeFirst()
        val item = waiting.removeFirstOrNull() ?: return
        speaking = true
        val current = run
        speak(item) {
            if (current == run) {
                speaking = false
                next()
            }
        }
    }
}
