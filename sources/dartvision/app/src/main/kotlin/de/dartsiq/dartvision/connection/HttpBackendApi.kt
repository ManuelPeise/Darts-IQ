package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.Point2
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONException
import org.json.JSONObject
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URI
import java.util.UUID
import kotlin.math.abs

/** [BackendApi] über HttpURLConnection: wenige kleine Anfragen, dafür lohnt keine Netzwerkbibliothek. */
class HttpBackendApi : BackendApi {
    override suspend fun claim(baseUrl: String, code: String, name: String): ClaimedBoard {
        val r = post(baseUrl, "Sensor/Claim", null, JSONObject().put("code", code).put("name", name))
        return ClaimedBoard(r.getString("sensorToken"), r.getString("deviceName"))
    }

    override suspend fun accessToken(baseUrl: String, sensorToken: String): String =
        post(baseUrl, "Sensor/Token", null, JSONObject().put("sensorToken", sensorToken)).getString("accessToken")

    override suspend fun heartbeat(baseUrl: String, accessToken: String, request: Heartbeat): HeartbeatReply {
        val body = JSONObject().put("state", request.status.state.wireName).put("wantsCorrections", request.wantsCorrections)
        request.status.problem?.let { body.put("problem", it.take(MAX_PROBLEM)) }
        request.correctionsCursor?.let { body.put("correctionsCursor", it) }
        val r = post(baseUrl, "Sensor/Heartbeat", accessToken, body)
        val list = r.optJSONArray("corrections")
        val corrections = (0 until (list?.length() ?: 0)).map { i ->
            val c = list!!.getJSONObject(i)
            BoardCorrection(
                UUID.fromString(c.getString("throwId")),
                if (c.optBoolean("isRemoved")) null else fieldFromBackend(c.getInt("segment"), c.getInt("multiplier")),
                if (c.isNull("positionXMm") || c.isNull("positionYMm")) null else Point2(c.getDouble("positionXMm"), c.getDouble("positionYMm")),
            )
        }
        val cursor = if (r.has("correctionsCursor")) r.getString("correctionsCursor") else null
        val empty = if (r.isNull("emptyBoardRequest")) null else r.getString("emptyBoardRequest")
        return HeartbeatReply(r.getString("deviceName"), r.optBoolean("isGameOpen"), corrections, cursor, empty)
    }

    override suspend fun announcements(baseUrl: String, accessToken: String, after: CallerCursor?): AnnouncementBatch {
        val query = if (after == null) "" else "?gameId=${after.gameId}&after=${after.sequence}"
        val r = request("GET", baseUrl, "Sensor/Announcements$query", accessToken, null, LONG_POLL_TIMEOUT_MS)
        if (!r.has("gameId")) return AnnouncementBatch(null, emptyList())
        val list = r.optJSONArray("items")
        val items = (0 until (list?.length() ?: 0)).map { i ->
            val a = list!!.getJSONObject(i)
            Announcement(a.getString("text"), a.getString("kind") == "PlayerCall")
        }
        return AnnouncementBatch(CallerCursor(r.getLong("gameId"), r.getInt("cursor")), items)
    }

    override suspend fun game(baseUrl: String, accessToken: String, known: BoardGame?): BoardGame? {
        val query = if (known == null) "" else "?gameId=${known.gameId}&version=${known.version}"
        val g = request("GET", baseUrl, "Sensor/Game$query", accessToken, null, LONG_POLL_TIMEOUT_MS).optJSONObject("game") ?: return null
        val players = g.getJSONArray("players")
        return BoardGame(
            gameId = g.getLong("gameId"),
            version = g.getLong("version"),
            title = g.getString("title"),
            isManual = g.optBoolean("isManual"),
            isFinished = g.optBoolean("isFinished"),
            players = (0 until players.length()).map { i ->
                val p = players.getJSONObject(i)
                BoardPlayer(p.getString("name"), p.getInt("legsWon"), p.getString("value"), p.optBoolean("isCurrent"), p.optBoolean("isWinner"))
            },
            checkout = if (g.isNull("checkout")) null else g.getString("checkout"),
            lastTurn = g.optJSONObject("lastTurn")?.let { t ->
                val darts = t.getJSONArray("darts")
                BoardTurn(
                    t.getString("playerName"), t.optBoolean("isBot"), t.getInt("points"), t.optBoolean("isBust"),
                    (0 until darts.length()).map { i ->
                        val d = darts.getJSONObject(i)
                        BoardDart(d.getString("label"), fieldFromBackend(d.getInt("segment"), d.getInt("multiplier")))
                    },
                )
            },
        )
    }

    override suspend fun sendDart(baseUrl: String, accessToken: String, dart: BoardEvent.Dart, ageMs: Long) {
        val (segment, multiplier) = dart.field.toBackend()
        val body = JSONObject()
            .put("throwId", dart.throwId.toString())
            .put("roundId", dart.roundId.toString())
            .put("segment", segment)
            .put("multiplier", multiplier)
            .put("isEstimated", dart.estimated)
            .put("ageMs", ageMs)
        dart.boardMm?.takeIf { abs(it.x) <= MAX_MM && abs(it.y) <= MAX_MM }?.let {
            body.put("positionXMm", it.x).put("positionYMm", it.y)
        }
        post(baseUrl, "Detection/Dart", accessToken, body)
    }

    override suspend fun sendRoundEnd(baseUrl: String, accessToken: String, event: BoardEvent.RoundEnd) {
        post(baseUrl, "Detection/RoundEnd", accessToken, JSONObject().put("roundId", event.roundId.toString()))
    }

    private suspend fun post(baseUrl: String, path: String, token: String?, body: JSONObject): JSONObject =
        request("POST", baseUrl, path, token, body, TIMEOUT_MS)

    private suspend fun request(
        method: String, baseUrl: String, path: String, token: String?, body: JSONObject?, readTimeoutMs: Int,
    ): JSONObject = withContext(Dispatchers.IO) {
        val connection = URI("$baseUrl/api/$path").toURL().openConnection() as HttpURLConnection
        try {
            connection.requestMethod = method
            connection.connectTimeout = TIMEOUT_MS
            connection.readTimeout = readTimeoutMs
            // Ein Umleiten würde das Token an eine andere Adresse schicken
            connection.instanceFollowRedirects = false
            connection.setRequestProperty("Accept", "application/json")
            if (token != null) connection.setRequestProperty("Authorization", "Bearer $token")
            if (body != null) {
                connection.doOutput = true
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8")
                connection.outputStream.use { it.write(body.toString().toByteArray()) }
            }

            val status = connection.responseCode
            val text = (if (status < 400) connection.inputStream else connection.errorStream)?.use { it.readBytes().decodeToString() }.orEmpty()
            if (status !in 200..299) throw BackendException(status, detailOf(text) ?: "Anfrage abgelehnt ($status)")
            if (text.isBlank()) JSONObject() else JSONObject(text)
        } catch (e: JSONException) {
            throw IOException("Unerwartete Antwort von $path", e)
        } finally {
            connection.disconnect()
        }
    }

    /** Text für Benutzer aus ProblemDetails; null, wenn die Antwort keines ist (z. B. Fehlerseite des Proxys). */
    private fun detailOf(text: String): String? = try {
        JSONObject(text).optString("detail").ifBlank { null }
    } catch (_: JSONException) {
        null
    }

    private companion object {
        const val TIMEOUT_MS = 5_000

        /** Der Server hält die Anfrage bis zu 20 s offen. */
        const val LONG_POLL_TIMEOUT_MS = 30_000
        const val MAX_PROBLEM = 200

        /** Das Backend nimmt nur Lagen bis hier an; weiter außen ist es ohnehin „daneben“. */
        const val MAX_MM = 300.0
    }
}
