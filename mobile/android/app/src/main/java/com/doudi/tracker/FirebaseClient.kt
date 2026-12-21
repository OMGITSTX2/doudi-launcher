package com.doudi.tracker

import android.util.Log
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.BufferedReader
import java.io.InputStreamReader
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder

data class CloudAccount(val email: String, val uid: String, val refreshToken: String)

class CloudError(message: String) : Exception(message)

class FirebaseClient(
    private val projectId: String,
    private val apiKey: String,
    private val uid: String,
    private val refreshToken: String
) {
    private var idToken: String = ""
    private var idTokenExpires: Long = 0L

    companion object {
        fun urlEncode(text: String): String = URLEncoder.encode(text, "UTF-8").replace("+", "%20")

        suspend fun signIn(apiKey: String, email: String, password: String): CloudAccount =
            authenticate("accounts:signInWithPassword", apiKey, email, password)

        suspend fun createAccount(apiKey: String, email: String, password: String): CloudAccount =
            authenticate("accounts:signUp", apiKey, email, password)

        private suspend fun authenticate(action: String, apiKey: String, email: String, password: String): CloudAccount =
            withContext(Dispatchers.IO) {
                val key = apiKey.trim()
                val mail = email.trim()
                if (key.isEmpty()) throw CloudError("Type the cloud project Web API key first.")
                if (mail.isEmpty()) throw CloudError("Type your email first.")
                if (password.isEmpty()) throw CloudError("Type your password first.")
                val url = URL("https://identitytoolkit.googleapis.com/v1/$action?key=${urlEncode(key)}")
                val conn = url.openConnection() as HttpURLConnection
                conn.requestMethod = "POST"
                conn.setRequestProperty("Content-Type", "application/json")
                conn.doOutput = true
                val body = JSONObject().apply {
                    put("email", mail); put("password", password); put("returnSecureToken", true)
                }.toString()
                OutputStreamWriter(conn.outputStream).use { it.write(body) }
                val code = conn.responseCode
                val resp = readBody(conn)
                val json = try { JSONObject(resp) } catch (e: Exception) { JSONObject() }
                if (code < 200 || code >= 300) {
                    val msg = json.optJSONObject("error")?.optString("message") ?: ""
                    throw CloudError(authErrorText(msg))
                }
                val access = json.optString("idToken")
                val refresh = json.optString("refreshToken")
                val localId = json.optString("localId")
                if (access.isEmpty() || refresh.isEmpty() || localId.isEmpty()) {
                    throw CloudError("The cloud did not return an account. Check the project settings, then try again.")
                }
                CloudAccount(mail, localId, refresh)
            }

        private fun readBody(conn: HttpURLConnection): String {
            val stream = if (conn.responseCode in 200..299) conn.inputStream else conn.errorStream
            return BufferedReader(InputStreamReader(stream)).use { it.readText() }
        }

        fun authErrorText(raw: String): String {
            val m = raw.trim().uppercase()
            if (m.contains("EMAIL_EXISTS")) return "This email already has an account. Press Sign in instead."
            if (m.contains("INVALID_LOGIN_CREDENTIALS") || m.contains("EMAIL_NOT_FOUND") || m.contains("INVALID_PASSWORD")) return "Wrong email or password. Try again."
            if (m.contains("WEAK_PASSWORD")) return "The password must have at least 6 characters."
            if (m.contains("INVALID_EMAIL") || m.contains("MISSING_EMAIL")) return "Type a valid email address."
            if (m.contains("MISSING_PASSWORD")) return "Type your password first."
            if (m.contains("TOO_MANY_ATTEMPTS")) return "Too many tries. Wait a minute, then try again."
            if (m.contains("OPERATION_NOT_ALLOWED")) return "Email sign-in is not turned on for this cloud project. Turn it on in the Firebase console."
            if (m.contains("API_KEY_INVALID") || m.contains("CONFIGURATION_NOT_FOUND")) return "The cloud project id or Web API key is wrong. Check them in Settings."
            if (m.contains("PERMISSION_DENIED")) return "The cloud refused this account. Check the Firestore rules of the project."
            return if (raw.trim().isEmpty()) "The cloud service answered with an error." else raw.trim()
        }

        fun firestoreErrorText(data: String): String {
            val json = try { JSONObject(data) } catch (e: Exception) { JSONObject() }
            val err = json.optJSONObject("error")
            val message = (err?.optString("message") ?: "") + " " + (err?.optString("status") ?: "")
            val upper = message.uppercase()
            if (upper.contains("PERMISSION_DENIED") || upper.contains("403")) return "The cloud refused this account. Check that the Firestore rules of the project allow only your own user."
            if (upper.contains("NOT_FOUND") || upper.contains("404")) return "The cloud database is not ready. Create the Firestore database in the Firebase project, then try again."
            if (upper.contains("SERVICE_DISABLED") || upper.contains("HAS NOT BEEN USED")) return "Cloud Firestore is not turned on for this project. Create the database in the Firebase console, then try again."
            if (upper.contains("INVALID_ARGUMENT") || upper.contains("400")) return "The cloud did not accept the data. Check the project id and Web API key in Settings."
            val trimmed = message.trim()
            return if (trimmed.isEmpty()) "The cloud service answered with an error." else "Cloud error: $trimmed"
        }
    }

    private fun gamesUrl(): String =
        "https://firestore.googleapis.com/v1/projects/${urlEncode(projectId)}/databases/(default)/documents/users/${urlEncode(uid)}/games"

    suspend fun accessToken(): String = withContext(Dispatchers.IO) {
        if (idToken.isNotEmpty() && idTokenExpires > System.currentTimeMillis() + 120_000) {
            return@withContext idToken
        }
        val url = URL("https://securetoken.googleapis.com/v1/token?key=${urlEncode(apiKey)}")
        val conn = url.openConnection() as HttpURLConnection
        conn.requestMethod = "POST"
        conn.setRequestProperty("Content-Type", "application/x-www-form-urlencoded")
        conn.doOutput = true
        val form = "grant_type=refresh_token&refresh_token=${urlEncode(refreshToken)}"
        OutputStreamWriter(conn.outputStream).use { it.write(form) }
        val code = conn.responseCode
        val resp = readBody(conn)
        val json = try { JSONObject(resp) } catch (e: Exception) { JSONObject() }
        if (code < 200 || code >= 300) {
            throw CloudError("Cloud sign-in is no longer valid. Open Settings, then sign in again.")
        }
        val access = json.optString("access_token")
        if (access.isEmpty()) throw CloudError("Cloud sign-in is no longer valid. Open Settings, then sign in again.")
        val expires = json.optString("expires_in", "3600").toIntOrNull() ?: 3600
        idToken = access
        idTokenExpires = System.currentTimeMillis() + (if (expires > 0) expires else 3600) * 1000L
        access
    }

    suspend fun downloadGames(): Map<String, CloudGameDoc> = withContext(Dispatchers.IO) {
        val access = accessToken()
        val docs = linkedMapOf<String, CloudGameDoc>()
        var pageToken: String? = null
        var pages = 0
        do {
            pages++
            if (pages > 100) break
            var urlText = gamesUrl() + "?pageSize=300"
            if (pageToken != null) urlText += "&pageToken=${urlEncode(pageToken)}"
            val url = URL(urlText)
            val conn = url.openConnection() as HttpURLConnection
            conn.setRequestProperty("Authorization", "Bearer $access")
            val code = conn.responseCode
            val resp = readBody(conn)
            if (code < 200 || code >= 300) throw CloudError(firestoreErrorText(resp))
            val json = try { JSONObject(resp) } catch (e: Exception) { JSONObject() }
            val arr = json.optJSONArray("documents")
            if (arr != null) {
                for (k in 0 until arr.length()) {
                    val item = arr.optJSONObject(k) ?: continue
                    val doc = parseDoc(item) ?: continue
                    docs[doc.gameId] = doc
                }
            }
            pageToken = json.optString("nextPageToken")
            if (pageToken.isNullOrEmpty()) pageToken = null
        } while (pageToken != null)
        docs
    }

    suspend fun writeDoc(doc: CloudGameDoc) = withContext(Dispatchers.IO) {
        val access = accessToken()
        val url = URL(gamesUrl() + "/" + urlEncode(doc.gameId))
        val conn = url.openConnection() as HttpURLConnection
        conn.requestMethod = "PATCH"
        conn.setRequestProperty("Authorization", "Bearer $access")
        conn.setRequestProperty("Content-Type", "application/json")
        conn.doOutput = true
        val fields = JSONObject().apply {
            put("data", JSONObject().put("stringValue", doc.data))
            put("updatedAtMs", JSONObject().put("integerValue", doc.updatedAtMs.toString()))
            put("deleted", JSONObject().put("booleanValue", doc.deleted))
        }
        val body = JSONObject().apply { put("fields", fields) }.toString()
        OutputStreamWriter(conn.outputStream).use { it.write(body) }
        val code = conn.responseCode
        val resp = readBody(conn)
        if (code < 200 || code >= 300) throw CloudError(firestoreErrorText(resp))
    }

    private fun readBody(conn: HttpURLConnection): String {
        val stream = if (conn.responseCode in 200..299) conn.inputStream else conn.errorStream
        return BufferedReader(InputStreamReader(stream)).use { it.readText() }
    }

    companion object {
        fun parseDoc(item: JSONObject): CloudGameDoc? {
            val name = item.optString("name")
            val slash = name.lastIndexOf('/')
            if (slash < 0 || slash >= name.length - 1) return null
            val rawId = name.substring(slash + 1)
            val id = java.net.URLDecoder.decode(rawId, "UTF-8")
            var doc = CloudGameDoc(gameId = id)
            val fields = item.optJSONObject("fields") ?: JSONObject()
            val dataField = fields.optJSONObject("data")
            if (dataField != null) doc.data = dataField.optString("stringValue", "")
            val deletedField = fields.optJSONObject("deleted")
            if (deletedField != null) doc.deleted = deletedField.optBoolean("booleanValue", false)
            val updatedField = fields.optJSONObject("updatedAtMs")
            if (updatedField != null) {
                val text = updatedField.optString("integerValue")
                if (text.isNotEmpty()) doc.updatedAtMs = text.toLongOrNull() ?: 0L
                else if (updatedField.has("doubleValue")) doc.updatedAtMs = updatedField.optDouble("doubleValue").toLong()
                else if (updatedField.has("integerValue")) {
                    // already handled
                }
            }
            return doc
        }
    }

    fun clearSession() {
        idToken = ""
        idTokenExpires = 0L
    }
}
