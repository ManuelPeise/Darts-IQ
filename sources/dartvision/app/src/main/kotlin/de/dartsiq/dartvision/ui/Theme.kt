package de.dartsiq.dartvision.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val Accent = Color(0xFF4CC38A)
val Warning = Color(0xFFF2B84B)
val Danger = Color(0xFFE5534B)
val Panel = Color(0xCC101418)

private val colors = darkColorScheme(
    primary = Accent,
    onPrimary = Color.Black,
    secondary = Color(0xFF8AB4F8),
    background = Color.Black,
    surface = Color(0xFF15191E),
    error = Danger,
)

@Composable
fun DartVisionTheme(content: @Composable () -> Unit) {
    MaterialTheme(colorScheme = colors, content = content)
}
