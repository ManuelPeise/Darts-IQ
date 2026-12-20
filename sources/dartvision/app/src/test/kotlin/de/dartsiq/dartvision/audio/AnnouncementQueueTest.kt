package de.dartsiq.dartvision.audio

import de.dartsiq.dartvision.connection.Announcement
import org.junit.Assert.assertEquals
import org.junit.Test

class AnnouncementQueueTest {
    private val spoken = ArrayList<String>()
    private val done = ArrayDeque<() -> Unit>()
    private val queue = AnnouncementQueue { item, finished ->
        spoken += item.text
        done += finished
    }

    private fun score(text: String) = Announcement(text, isPlayerCall = false)
    private fun call(text: String) = Announcement(text, isPlayerCall = true)

    @Test
    fun `spricht nacheinander und laesst ueberholte Aufrufe weg`() {
        queue.add(listOf(score("Sixty"), call("Bot, you require 241.")))
        queue.add(listOf(score("Bust!"), call("Tom, you require 301.")))
        assertEquals(listOf("Sixty"), spoken)
        done.removeFirst()()
        assertEquals(listOf("Sixty", "Bust!"), spoken)
        done.removeFirst()()
        assertEquals(listOf("Sixty", "Bust!", "Tom, you require 301."), spoken)
    }

    @Test
    fun `nach dem Leeren zaehlt die alte Rueckmeldung nicht`() {
        queue.add(listOf(score("Sixty"), score("alt")))
        queue.clear()
        queue.add(listOf(score("Game On!"), score("Tom, throw first!")))
        done.removeFirst()()
        assertEquals(listOf("Sixty", "Game On!"), spoken)
    }
}
