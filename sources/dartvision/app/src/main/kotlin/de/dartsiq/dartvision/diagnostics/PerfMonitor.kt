package de.dartsiq.dartvision.diagnostics

import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.ApplicationInfo
import android.os.BatteryManager
import android.os.Build
import android.os.Debug
import android.os.Handler
import android.os.HandlerThread
import android.os.Looper
import android.os.PowerManager
import android.os.Process
import android.os.SystemClock
import android.view.FrameMetrics
import android.view.Window
import java.util.concurrent.Executors
import java.util.concurrent.RejectedExecutionException
import java.util.concurrent.ScheduledExecutorService
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean
import java.util.concurrent.atomic.AtomicInteger

/**
 * Reine Messung, ändert nichts am Ablauf: App-Start, Kalibrierdauer, CPU, Speicher, Temperatur und UI-Reaktion.
 * Protokolle perf_events.csv und perf_samples.csv liegen neben timing.csv in der Sitzung
 * (Auswertung: tools/reference/perf_report.py). Messung und Schreiben laufen auf einem eigenen Thread.
 */
class PerfMonitor(context: Context) {
    /** Verbindung zur Sitzung, siehe [start]. */
    interface Session {
        /** Analysierte Vorschau-Frames seit dem Start. */
        val analysedFrames: Int
        val images: Int
        fun write(name: String, text: String)
    }

    private val appContext = context.applicationContext
    private val power = appContext.getSystemService(Context.POWER_SERVICE) as PowerManager
    private val executor: ScheduledExecutorService = Executors.newSingleThreadScheduledExecutor()
    private val mainHandler = Handler(Looper.getMainLooper())
    private val frameThread = HandlerThread("perf-frames").apply { start() }

    /** Erster Start im Prozess zählt ab Prozessstart, eine neu erzeugte Activity ab ihrer Erzeugung. */
    private val coldStart = firstInProcess.getAndSet(false)
    private val startBaseMs = if (coldStart) Process.getStartElapsedRealtime() else SystemClock.elapsedRealtime()

    private val events = ArrayList<String>()
    private val samples = ArrayList<String>()
    private val uiDelay = DelayStats()
    private val frameTimes = DelayStats()
    private val lateFrames = AtomicInteger()
    private val probePending = AtomicBoolean()
    private val firstFrame = AtomicBoolean()

    @Volatile private var session: Session? = null
    @Volatile private var foreground = false

    // Nur vom Mess-Thread verwendet
    private var lastWallMs = 0L
    private var lastCpuMs = 0L
    private var lastFrames = 0
    private var tick = 0

    private val frameListener = Window.OnFrameMetricsAvailableListener { _, metrics, _ ->
        if (firstFrame.compareAndSet(false, true)) startMark("erster_ui_frame")
        val total = metrics.getMetric(FrameMetrics.TOTAL_DURATION)
        val deadline = if (Build.VERSION.SDK_INT >= 31) metrics.getMetric(FrameMetrics.DEADLINE) else DEFAULT_DEADLINE_NS
        frameTimes.add(total / 1e6)
        if (total > deadline) lateFrames.incrementAndGet()
    }

    private fun uptimeS() = (SystemClock.elapsedRealtime() - startBaseMs) / 1000.0

    private fun add(category: String, name: String, value: String, unit: String = "", note: String = "") {
        val row = PerfLog.event(uptimeS(), category, name, value, unit, note)
        synchronized(events) { events += row }
    }

    /** Meilenstein des App-Starts: Zeit seit Prozessstart (bzw. seit Erzeugung der Activity). */
    fun startMark(name: String) {
        add("start", name, (SystemClock.elapsedRealtime() - startBaseMs).toString(), "ms", if (coldStart) "kaltstart" else "activity_neu")
    }

    fun calibration(timing: CalibrationTiming, result: String) {
        add("kalibrierung", "gesamt", PerfLog.num(timing.totalMs), "ms", result)
        timing.captureMs?.let { add("kalibrierung", "aufnahme", PerfLog.num(it), "ms", result) }
        timing.computeMs?.let { add("kalibrierung", "berechnung", PerfLog.num(it), "ms", result) }
        timing.saveMs?.let { add("kalibrierung", "speichern", PerfLog.num(it), "ms", result) }
        submit(::flush)
    }

    /** Beginnt die laufende Messung und hält fest, welcher Stand gemessen wird. */
    fun start(window: Window, target: Session, modelName: String?) {
        session = target
        val info = appContext.packageManager.getPackageInfo(appContext.packageName, 0)
        val debuggable = appContext.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0
        add("info", "app_version", info.versionName.orEmpty())
        add("info", "build", if (debuggable) "debug" else "release")
        add("info", "modell", modelName ?: "klassisch")
        add("info", "geraet", "${Build.MANUFACTURER} ${Build.MODEL}, Android ${Build.VERSION.RELEASE}")
        window.addOnFrameMetricsAvailableListener(frameListener, Handler(frameThread.looper))
        submit {
            lastWallMs = SystemClock.elapsedRealtime()
            lastCpuMs = Process.getElapsedCpuTime()
            lastFrames = target.analysedFrames
        }
        executor.scheduleWithFixedDelay({ guarded(::probeUi) }, PROBE_MS, PROBE_MS, TimeUnit.MILLISECONDS)
        executor.scheduleWithFixedDelay({ guarded(::sample) }, SAMPLE_MS, SAMPLE_MS, TimeUnit.MILLISECONDS)
    }

    fun setForeground(value: Boolean) {
        foreground = value
        if (!value) submit(::flush)
    }

    /** Letzte Werte schreiben und Messung beenden; bereits eingereihte Schreibaufträge laufen noch zu Ende. */
    fun stop(window: Window) {
        try {
            window.removeOnFrameMetricsAvailableListener(frameListener)
        } catch (_: IllegalArgumentException) {
            // Listener war nicht (mehr) angemeldet
        }
        frameThread.quitSafely()
        submit(::flush)
        executor.shutdown()
    }

    /** Wie lange wartet eine Aufgabe auf den UI-Thread? Höchstens eine Probe gleichzeitig. */
    private fun probeUi() {
        if (!foreground || !probePending.compareAndSet(false, true)) return
        val t = System.nanoTime()
        mainHandler.post {
            uiDelay.add((System.nanoTime() - t) / 1e6)
            probePending.set(false)
        }
    }

    private fun sample() {
        val s = session ?: return
        val wall = SystemClock.elapsedRealtime()
        val cpu = Process.getElapsedCpuTime()
        val frames = s.analysedFrames
        val dt = (wall - lastWallMs).coerceAtLeast(1)
        val runtime = Runtime.getRuntime()
        val battery = appContext.registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED))
        val level = battery?.getIntExtra(BatteryManager.EXTRA_LEVEL, -1) ?: -1
        val scale = battery?.getIntExtra(BatteryManager.EXTRA_SCALE, -1) ?: -1
        val row = PerfSample(
            uptimeS = uptimeS(),
            intervalS = dt / 1000.0,
            foreground = foreground,
            images = s.images,
            analysisFps = (frames - lastFrames) * 1000.0 / dt,
            cpuPercent = (cpu - lastCpuMs) * 100.0 / dt,
            javaHeapMb = (runtime.totalMemory() - runtime.freeMemory()) / MB,
            nativeHeapMb = Debug.getNativeHeapAllocatedSize() / MB,
            pssMb = if (tick % PSS_EVERY_SAMPLES == 0) Debug.getPss() / 1024.0 else null,
            thermalStatus = power.currentThermalStatus,
            thermalHeadroom = if (Build.VERSION.SDK_INT >= 30) power.getThermalHeadroom(0).toDouble() else null,
            batteryTempC = battery?.getIntExtra(BatteryManager.EXTRA_TEMPERATURE, Int.MIN_VALUE)
                ?.takeIf { it != Int.MIN_VALUE }?.let { it / 10.0 },
            batteryPercent = if (level >= 0 && scale > 0) level * 100 / scale else null,
            charging = battery?.let { it.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0 },
            uiDelay = uiDelay.take(),
            frames = frameTimes.take(),
            lateFrames = lateFrames.getAndSet(0),
        )
        samples += PerfLog.sample(row)
        lastWallMs = wall
        lastCpuMs = cpu
        lastFrames = frames
        tick++
        if (tick % FLUSH_EVERY_SAMPLES == 0) flush()
    }

    private fun flush() {
        val s = session ?: return
        val eventRows = synchronized(events) { events.toList() }
        s.write(
            PerfLog.EVENTS_FILE,
            PerfLog.file("DartVision Messereignisse; Start-Werte = Zeit seit Prozessstart", PerfLog.EVENTS_HEADER, eventRows),
        )
        if (samples.isNotEmpty()) {
            s.write(
                PerfLog.SAMPLES_FILE,
                PerfLog.file("DartVision Systemwerte; cpu_prozent: 100 = ein Kern; ui_* = Wartezeit auf den UI-Thread", PerfLog.SAMPLES_HEADER, samples),
            )
        }
    }

    private fun submit(task: () -> Unit) {
        try {
            executor.execute { guarded(task) }
        } catch (_: RejectedExecutionException) {
            // Messung bereits beendet
        }
    }

    /** Ein Messfehler darf weder die App noch die weitere Messung stoppen. */
    private fun guarded(task: () -> Unit) {
        try {
            task()
        } catch (e: Exception) {
            android.util.Log.w("DartVision", "Leistungsmessung fehlgeschlagen", e)
        }
    }

    private companion object {
        val firstInProcess = AtomicBoolean(true)
        const val SAMPLE_MS = 10_000L
        const val PROBE_MS = 250L
        const val PSS_EVERY_SAMPLES = 6
        const val FLUSH_EVERY_SAMPLES = 6
        const val DEFAULT_DEADLINE_NS = 16_666_667L
        const val MB = 1048576.0
    }
}
