import Foundation

/// An account after sign in or sign up.
struct CloudAccount: Sendable {
    let email: String
    let uid: String
    let refreshToken: String
}

enum CloudError: LocalizedError {
    case message(String)

    var errorDescription: String? {
        switch self {
        case .message(let text):
            return text
        }
    }
}

/// Talks to Firebase Authentication and Cloud Firestore with REST, the same
/// way the PC does. No Firebase SDK and no CocoaPods needed.
final class FirebaseClient {
    private let projectId: String
    private let apiKey: String
    private let uid: String
    private let refreshToken: String

    private var idToken = ""
    private var idTokenExpires = Date.distantPast

    private static let sharedSession: URLSession = {
        let config = URLSessionConfiguration.default
        config.timeoutIntervalForRequest = 30
        config.timeoutIntervalForResource = 60
        return URLSession(configuration: config)
    }()

    private static let urlSafe: CharacterSet = {
        var set = CharacterSet.alphanumerics
        set.insert(charactersIn: "-._~")
        return set
    }()

    init(projectId: String, apiKey: String, uid: String, refreshToken: String) {
        self.projectId = projectId
        self.apiKey = apiKey
        self.uid = uid
        self.refreshToken = refreshToken
    }

    // ---------------------------------------------------------------- accounts

    static func signIn(apiKey: String, email: String, password: String) async throws -> CloudAccount {
        try await authenticate(action: "accounts:signInWithPassword", apiKey: apiKey, email: email, password: password)
    }

    static func createAccount(apiKey: String, email: String, password: String) async throws -> CloudAccount {
        try await authenticate(action: "accounts:signUp", apiKey: apiKey, email: email, password: password)
    }

    private static func authenticate(action: String, apiKey: String, email: String, password: String) async throws -> CloudAccount {
        let key = apiKey.trimmingCharacters(in: .whitespacesAndNewlines)
        let mail = email.trimmingCharacters(in: .whitespacesAndNewlines)
        if key.isEmpty { throw CloudError.message("Type the cloud project Web API key first.") }
        if mail.isEmpty { throw CloudError.message("Type your email first.") }
        if password.isEmpty { throw CloudError.message("Type your password first.") }

        guard let url = URL(string: "https://identitytoolkit.googleapis.com/v1/\(action)?key=\(urlEncode(key))") else {
            throw CloudError.message("The cloud project Web API key is not valid.")
        }

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.httpBody = try JSONSerialization.data(withJSONObject: [
            "email": mail,
            "password": password,
            "returnSecureToken": true,
        ])

        let (code, data) = try await send(request)
        let json = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]

        if code < 200 || code >= 300 {
            let message = (json["error"] as? [String: Any])?["message"] as? String ?? ""
            throw CloudError.message(authErrorText(message))
        }

        let access = json["idToken"] as? String ?? ""
        let refresh = json["refreshToken"] as? String ?? ""
        let localId = json["localId"] as? String ?? ""
        if access.isEmpty || refresh.isEmpty || localId.isEmpty {
            throw CloudError.message("The cloud did not return an account. Check the project settings, then try again.")
        }

        return CloudAccount(email: mail, uid: localId, refreshToken: refresh)
    }

    /// Forgot the short-lived access token. The refresh token stays.
    func clearSession() {
        idToken = ""
        idTokenExpires = Date.distantPast
    }

    func accessToken() async throws -> String {
        if !idToken.isEmpty && idTokenExpires > Date().addingTimeInterval(120) {
            return idToken
        }

        guard let url = URL(string: "https://securetoken.googleapis.com/v1/token?key=\(Self.urlEncode(apiKey))") else {
            throw CloudError.message("The cloud project Web API key is not valid.")
        }

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/x-www-form-urlencoded", forHTTPHeaderField: "Content-Type")
        let form = "grant_type=refresh_token&refresh_token=\(Self.urlEncode(refreshToken))"
        request.httpBody = form.data(using: .utf8)

        let (code, data) = try await Self.send(request)
        let json = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]

        if code < 200 || code >= 300 {
            throw CloudError.message("Cloud sign-in is no longer valid. Open Settings, then sign in again.")
        }

        let access = json["access_token"] as? String ?? ""
        if access.isEmpty {
            throw CloudError.message("Cloud sign-in is no longer valid. Open Settings, then sign in again.")
        }

        let expiresText = "\(json["expires_in"] ?? "3600")"
        let expires = Int(expiresText) ?? 3600

        idToken = access
        idTokenExpires = Date().addingTimeInterval(TimeInterval(expires > 0 ? expires : 3600))
        return access
    }

    // ---------------------------------------------------------------- games

    private func gamesUrl() -> String {
        "https://firestore.googleapis.com/v1/projects/\(Self.urlEncode(projectId))/databases/(default)/documents/users/\(Self.urlEncode(uid))/games"
    }

    func downloadGames() async throws -> [String: CloudGameDoc] {
        let access = try await accessToken()
        var docs: [String: CloudGameDoc] = [:]
        var pageToken: String?
        var pages = 0

        repeat {
            pages += 1
            if pages > 100 { break }

            var urlText = gamesUrl() + "?pageSize=300"
            if let pageToken {
                urlText += "&pageToken=\(Self.urlEncode(pageToken))"
            }
            guard let url = URL(string: urlText) else {
                throw CloudError.message("The cloud project id is not valid.")
            }

            var request = URLRequest(url: url)
            request.setValue("Bearer \(access)", forHTTPHeaderField: "Authorization")

            let (code, data) = try await Self.send(request)
            if code < 200 || code >= 300 {
                throw CloudError.message(Self.firestoreErrorText(data))
            }

            let json = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
            if let list = json["documents"] as? [[String: Any]] {
                for item in list {
                    if let doc = Self.parseDoc(item) {
                        docs[doc.gameId] = doc
                    }
                }
            }

            pageToken = json["nextPageToken"] as? String
            if pageToken?.isEmpty == true { pageToken = nil }
        } while pageToken != nil

        return docs
    }

    func writeDoc(_ doc: CloudGameDoc) async throws {
        let access = try await accessToken()
        guard let url = URL(string: gamesUrl() + "/" + Self.urlEncode(doc.gameId)) else {
            throw CloudError.message("The game id is not valid.")
        }

        var request = URLRequest(url: url)
        request.httpMethod = "PATCH"
        request.setValue("Bearer \(access)", forHTTPHeaderField: "Authorization")
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        let body: [String: Any] = [
            "fields": [
                "data": ["stringValue": doc.data],
                "updatedAtMs": ["integerValue": String(doc.updatedAtMs)],
                "deleted": ["booleanValue": doc.deleted],
            ],
        ]
        request.httpBody = try JSONSerialization.data(withJSONObject: body)

        let (code, data) = try await Self.send(request)
        if code < 200 || code >= 300 {
            throw CloudError.message(Self.firestoreErrorText(data))
        }
    }

    // ---------------------------------------------------------------- format helpers

    static func parseDoc(_ item: [String: Any]) -> CloudGameDoc? {
        guard let name = item["name"] as? String,
              let slash = name.lastIndex(of: "/"),
              slash < name.index(before: name.endIndex) else { return nil }

        let rawId = String(name[name.index(after: slash)...])
        let id = rawId.removingPercentEncoding ?? rawId
        var doc = CloudGameDoc(gameId: id)

        let fields = item["fields"] as? [String: Any] ?? [:]
        if let dataField = fields["data"] as? [String: Any] {
            doc.data = dataField["stringValue"] as? String ?? ""
        }
        if let deletedField = fields["deleted"] as? [String: Any] {
            doc.deleted = deletedField["booleanValue"] as? Bool ?? false
        }
        if let updatedField = fields["updatedAtMs"] as? [String: Any] {
            if let text = updatedField["integerValue"] as? String, let value = Int64(text) {
                doc.updatedAtMs = value
            } else if let number = updatedField["doubleValue"] as? NSNumber {
                doc.updatedAtMs = number.int64Value
            } else if let number = updatedField["integerValue"] as? NSNumber {
                doc.updatedAtMs = number.int64Value
            }
        }

        return doc
    }

    static func authErrorText(_ raw: String) -> String {
        let message = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        let upper = message.uppercased()
        if upper.contains("EMAIL_EXISTS") { return "This email already has an account. Press Sign in instead." }
        if upper.contains("INVALID_LOGIN_CREDENTIALS") || upper.contains("EMAIL_NOT_FOUND") || upper.contains("INVALID_PASSWORD") {
            return "Wrong email or password. Try again."
        }
        if upper.contains("WEAK_PASSWORD") { return "The password must have at least 6 characters." }
        if upper.contains("INVALID_EMAIL") || upper.contains("MISSING_EMAIL") { return "Type a valid email address." }
        if upper.contains("MISSING_PASSWORD") { return "Type your password first." }
        if upper.contains("TOO_MANY_ATTEMPTS") { return "Too many tries. Wait a minute, then try again." }
        if upper.contains("OPERATION_NOT_ALLOWED") {
            return "Email sign-in is not turned on for this cloud project. Turn it on in the Firebase console."
        }
        if upper.contains("API_KEY_INVALID") || upper.contains("CONFIGURATION_NOT_FOUND") {
            return "The cloud project id or Web API key is wrong. Check them in Settings."
        }
        if upper.contains("PERMISSION_DENIED") {
            return "The cloud refused this account. Check the Firestore rules of the project."
        }
        return message.isEmpty ? "The cloud service answered with an error." : message
    }

    static func firestoreErrorText(_ data: Data) -> String {
        let json = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any]
        let error = json?["error"] as? [String: Any]
        let message = (error?["message"] as? String ?? "") + " " + (error?["status"] as? String ?? "")
        let upper = message.uppercased()
        if upper.contains("PERMISSION_DENIED") || upper.contains("403") {
            return "The cloud refused this account. Check that the Firestore rules of the project allow only your own user."
        }
        if upper.contains("NOT_FOUND") || upper.contains("404") {
            return "The cloud database is not ready. Create the Firestore database in the Firebase project, then try again."
        }
        if upper.contains("SERVICE_DISABLED") || upper.contains("HAS NOT BEEN USED") {
            return "Cloud Firestore is not turned on for this project. Create the database in the Firebase console, then try again."
        }
        if upper.contains("INVALID_ARGUMENT") || upper.contains("400") {
            return "The cloud did not accept the data. Check the project id and Web API key in Settings."
        }
        let trimmed = message.trimmingCharacters(in: .whitespacesAndNewlines)
        return trimmed.isEmpty ? "The cloud service answered with an error." : "Cloud error: \(trimmed)"
    }

    static func urlEncode(_ text: String) -> String {
        text.addingPercentEncoding(withAllowedCharacters: urlSafe) ?? text
    }

    // ---------------------------------------------------------------- HTTP

    private static func send(_ request: URLRequest) async throws -> (Int, Data) {
        do {
            let (data, response) = try await sharedSession.data(for: request)
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            return (code, data)
        } catch {
            throw CloudError.message("Cannot reach the cloud service. Check the internet connection, then try again.")
        }
    }
}
