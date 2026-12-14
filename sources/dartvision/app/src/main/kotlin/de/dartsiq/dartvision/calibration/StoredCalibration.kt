package de.dartsiq.dartvision.calibration

import android.util.Base64
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.ResidualStats
import de.dartsiq.dartvision.vision.monitor.LumaThumbnail
import org.json.JSONArray
import org.json.JSONObject

/** Gespeicherte Kalibrierung inkl. Referenz-Vorschau für die Bewegungsprüfung. */
data class StoredCalibration(
    val boardFromImage: Homography,
    val profile: BoardProfile,
    val rings: ResidualStats,
    val wires: ResidualStats,
    val colorAgreement: Int,
    val upAlignment: Double,
    val imageWidth: Int,
    val imageHeight: Int,
    val zoomRatio: Float,
    val createdAtUtc: String,
    val shotName: String,
    /** Analyse-Stream-Vorschau zum Zeitpunkt der Kalibrierung (null, wenn keine verfügbar war). */
    val reference: LumaThumbnail?,
) {
    /** Für Prüfungen, die eine [BoardCalibration] erwarten (z. B. Sichtbarkeit). */
    fun toBoardCalibration() = de.dartsiq.dartvision.vision.calibration.BoardCalibration(
        boardFromImage = boardFromImage,
        profile = profile,
        rings = rings,
        wires = wires,
        colorAgreement = colorAgreement,
        upAlignment = upAlignment,
        bullImage = boardFromImage.inverse().map(de.dartsiq.dartvision.geometry.Point2.ORIGIN),
        imageWidth = imageWidth,
        imageHeight = imageHeight,
    )

    fun toJson(): JSONObject = JSONObject().apply {
        put("version", 1)
        put("boardFromImage", JSONArray(boardFromImage.m.toList()))
        put("profile", JSONObject().apply {
            put("tripleCenterMm", profile.tripleCenterMm)
            put("tripleWidthMm", profile.tripleWidthMm)
            put("doubleCenterMm", profile.doubleCenterMm)
            put("doubleWidthMm", profile.doubleWidthMm)
        })
        put("rings", stats(rings))
        put("wires", stats(wires))
        put("colorAgreement", colorAgreement)
        put("upAlignment", upAlignment)
        put("imageWidth", imageWidth)
        put("imageHeight", imageHeight)
        put("zoomRatio", zoomRatio.toDouble())
        put("createdAtUtc", createdAtUtc)
        put("shotName", shotName)
        reference?.let {
            put("reference", JSONObject().apply {
                put("width", it.width)
                put("height", it.height)
                put("data", Base64.encodeToString(it.data, Base64.NO_WRAP))
            })
        }
    }

    companion object {
        private fun stats(s: ResidualStats) = JSONObject().apply {
            put("count", s.count)
            put("rmsMm", s.rmsMm)
            put("maxMm", s.maxMm)
        }

        private fun statsOf(o: JSONObject) = ResidualStats(o.getInt("count"), o.getDouble("rmsMm"), o.getDouble("maxMm"))

        fun fromJson(o: JSONObject): StoredCalibration {
            require(o.getInt("version") == 1) { "Unbekannte Version der Kalibrierung" }
            val m = o.getJSONArray("boardFromImage")
            val p = o.getJSONObject("profile")
            val ref = o.optJSONObject("reference")?.let {
                LumaThumbnail(it.getInt("width"), it.getInt("height"), Base64.decode(it.getString("data"), Base64.NO_WRAP))
            }
            return StoredCalibration(
                boardFromImage = Homography(DoubleArray(9) { m.getDouble(it) }),
                profile = BoardProfile(
                    p.getDouble("tripleCenterMm"), p.getDouble("tripleWidthMm"),
                    p.getDouble("doubleCenterMm"), p.getDouble("doubleWidthMm"),
                ),
                rings = statsOf(o.getJSONObject("rings")),
                wires = statsOf(o.getJSONObject("wires")),
                colorAgreement = o.getInt("colorAgreement"),
                upAlignment = o.getDouble("upAlignment"),
                imageWidth = o.getInt("imageWidth"),
                imageHeight = o.getInt("imageHeight"),
                zoomRatio = o.getDouble("zoomRatio").toFloat(),
                createdAtUtc = o.getString("createdAtUtc"),
                shotName = o.getString("shotName"),
                reference = ref,
            )
        }
    }
}
