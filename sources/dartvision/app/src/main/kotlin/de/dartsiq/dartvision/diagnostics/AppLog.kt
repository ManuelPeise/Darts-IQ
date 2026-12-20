package de.dartsiq.dartvision.diagnostics

import android.content.Context
import java.io.File
import java.time.Instant
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import kotlin.coroutines.cancellation.CancellationException

/**
 * Protokoll der App: Logcat und Datei im App-Speicher (auch im Release, ohne Bilder). Abstürze werden mitgeschrieben.
 * Nie Tokens, Zugangsdaten oder Verbindungscodes protokollieren: Die Datei lässt sich weitergeben.
 */
object AppLog {
    private const val TAG = "DartVision"
    private val writer = Executors.newSingleThreadExecutor { Thread(it, "AppLog").apply { isDaemon = true } }

    @Volatile
    private var file: LogFile? = null

    /** Einmal je Prozess; weitere Aufrufe (Activity neu erzeugt) ändern nichts. */
    @Synchronized
    fun install(context: Context) {
        if (file != null) return
        val log = LogFile(File(context.filesDir, "log"))
        file = log
        val system = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { thread, error ->
            try {
                drain()
                log.write(Instant.now(), 'E', "Absturz in ${thread.name}", error)
            } catch (_: Throwable) {
                // Der Absturz selbst geht vor
            }
            system?.uncaughtException(thread, error)
        }
    }

    fun i(text: String) {
        android.util.Log.i(TAG, text)
        write('I', text, null)
    }

    fun w(text: String, error: Throwable? = null) {
        android.util.Log.w(TAG, text, error)
        write('W', text, error)
    }

    fun e(text: String, error: Throwable? = null) {
        android.util.Log.e(TAG, text, error)
        write('E', text, error)
    }

    /** Führt [block] aus; Fehler und Speichermangel landen im Protokoll, Ergebnis ist dann null. */
    inline fun <T> guard(what: String, block: () -> T): T? = try {
        block()
    } catch (cancelled: CancellationException) {
        throw cancelled
    } catch (error: Exception) {
        e("$what fehlgeschlagen", error)
        null
    } catch (error: OutOfMemoryError) {
        e("$what: zu wenig Speicher", error)
        null
    }

    /** Protokolldateien auf aktuellem Stand, älteste zuerst. */
    fun files(): List<File> {
        drain()
        return file?.files().orEmpty()
    }

    private fun write(level: Char, text: String, error: Throwable?) {
        val log = file ?: return
        val now = Instant.now()
        writer.execute { log.write(now, level, text, error) }
    }

    private fun drain() {
        writer.submit { }.get(1, TimeUnit.SECONDS)
    }
}
