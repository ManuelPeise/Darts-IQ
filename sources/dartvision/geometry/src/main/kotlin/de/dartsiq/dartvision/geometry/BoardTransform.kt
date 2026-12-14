package de.dartsiq.dartvision.geometry

/**
 * Umrechnung zwischen Kamerabild und Scheibenebene auf Basis einer Kalibrierung.
 * Nur für Punkte, die in der Scheibenebene liegen (z. B. Eintrittspunkt einer Dartspitze).
 */
class BoardTransform(val boardFromImage: Homography) {
    val imageFromBoard: Homography = boardFromImage.inverse()

    fun toBoard(image: Point2): Point2 = boardFromImage.map(image)

    fun toImage(board: Point2): Point2 = imageFromBoard.map(board)

    /** Abstand zum Bull in mm. */
    fun radiusMm(image: Point2): Double = toBoard(image).length

    /** Zahl des Sektors, in dem der Bildpunkt liegt (ohne Ringzuordnung). */
    fun sectorNumber(image: Point2): Int = BoardDimensions.sectorNumberAt(toBoard(image).angle)
}
