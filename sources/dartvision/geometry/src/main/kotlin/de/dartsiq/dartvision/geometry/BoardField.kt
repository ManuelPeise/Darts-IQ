package de.dartsiq.dartvision.geometry

import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.sin

/** Ring eines Treffers. */
enum class BoardRing { DOUBLE_BULL, OUTER_BULL, TRIPLE, DOUBLE, SINGLE, MISS }

/** Getroffenes Feld; [sector] ist die Zahl (1..20), bei Bull/Miss 0. */
data class BoardField(val ring: BoardRing, val sector: Int) {
    val score: Int
        get() = when (ring) {
            BoardRing.DOUBLE_BULL -> 50
            BoardRing.OUTER_BULL -> 25
            BoardRing.TRIPLE -> 3 * sector
            BoardRing.DOUBLE -> 2 * sector
            BoardRing.SINGLE -> sector
            BoardRing.MISS -> 0
        }

    /** Kurzform wie in den Prüfdateien: DB, SB, T20, D5, S1, Miss. */
    val label: String
        get() = when (ring) {
            BoardRing.DOUBLE_BULL -> "DB"
            BoardRing.OUTER_BULL -> "SB"
            BoardRing.TRIPLE -> "T$sector"
            BoardRing.DOUBLE -> "D$sector"
            BoardRing.SINGLE -> "S$sector"
            BoardRing.MISS -> "Miss"
        }

    override fun toString() = label

    /** Mitte des Felds in Scheibenkoordinaten (mm), für Darts ohne gemessene Lage; „Miss“ liegt unter der Scheibe. */
    fun center(profile: BoardProfile): Point2 {
        val radius = when (ring) {
            BoardRing.DOUBLE_BULL -> return Point2(0.0, 0.0)
            BoardRing.OUTER_BULL -> return Point2((BoardDimensions.DOUBLE_BULL_RADIUS + BoardDimensions.OUTER_BULL_RADIUS) / 2, 0.0)
            BoardRing.MISS -> return Point2(0.0, -(profile.doubleOuterMm + 22.0))
            BoardRing.TRIPLE -> profile.tripleCenterMm
            BoardRing.DOUBLE -> profile.doubleCenterMm
            BoardRing.SINGLE -> (profile.tripleOuterMm + profile.doubleInnerMm) / 2
        }
        val angle = BoardDimensions.sectorCenterAngle(BoardDimensions.SECTORS.indexOf(sector))
        return Point2(radius * cos(angle), radius * sin(angle))
    }

    companion object {
        /** Feld eines Punkts in Scheibenkoordinaten (mm) mit den Ringlagen der Scheibe ([profile]). */
        fun at(p: Point2, profile: BoardProfile): BoardField {
            val r = hypot(p.x, p.y)
            val sector = BoardDimensions.sectorNumberAt(atan2(p.y, p.x))
            return when {
                r < BoardDimensions.DOUBLE_BULL_RADIUS -> BoardField(BoardRing.DOUBLE_BULL, 0)
                r < BoardDimensions.OUTER_BULL_RADIUS -> BoardField(BoardRing.OUTER_BULL, 0)
                r >= profile.tripleInnerMm && r <= profile.tripleOuterMm -> BoardField(BoardRing.TRIPLE, sector)
                r >= profile.doubleInnerMm && r <= profile.doubleOuterMm -> BoardField(BoardRing.DOUBLE, sector)
                r > profile.doubleOuterMm -> BoardField(BoardRing.MISS, 0)
                else -> BoardField(BoardRing.SINGLE, sector)
            }
        }
    }
}
