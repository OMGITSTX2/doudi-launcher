import SwiftUI

struct RootView: View {
    @EnvironmentObject private var model: AppModel

    var body: some View {
        NavigationStack {
            Group {
                if model.isConfigured {
                    LibraryView()
                } else {
                    SetupView()
                }
            }
        }
        .task {
            model.start()
        }
    }
}

struct SetupView: View {
    @EnvironmentObject private var model: AppModel
    @State private var projectId = ""
    @State private var apiKey = ""
    @State private var email = ""
    @State private var password = ""
    @State private var busy = false

    var body: some View {
        Form {
            Section("Cloud sync") {
                Text("Connect Doudi Tracker to the same cloud sync account as your PC.")
            }
            Section("Firebase project") {
                TextField("Project id", text: $projectId)
                    .textInputAutocapitalization(.never)
                    .autocorrectionDisabled()
                TextField("Web API key", text: $apiKey)
                    .textInputAutocapitalization(.never)
                    .autocorrectionDisabled()
            }
            Section("Account") {
                TextField("Email", text: $email)
                    .keyboardType(.emailAddress)
                    .textInputAutocapitalization(.never)
                    .autocorrectionDisabled()
                SecureField("Password (at least 6 characters)", text: $password)
            }
            Section {
                Button("Sign in") { run(create: false) }
                    .disabled(busy)
                Button("Create account") { run(create: true) }
                    .disabled(busy)
            }
            if !model.status.isEmpty {
                Section {
                    Text(model.status)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
            }
            Section {
                Text("Use the same project id, Web API key, email and password as on your PC. If the PC already made the account, press Sign in.")
                    .font(.footnote)
                    .foregroundStyle(.secondary)
            }
        }
        .onAppear {
            if projectId.isEmpty { projectId = model.projectId }
            if apiKey.isEmpty { apiKey = model.apiKey }
            if email.isEmpty { email = model.email }
        }
        .navigationTitle("Doudi Tracker")
    }

    private func run(create: Bool) {
        model.saveSettings(projectId: projectId, apiKey: apiKey)
        busy = true
        Task { @MainActor in
            if create {
                _ = await model.createAccount(email: email, password: password)
            } else {
                _ = await model.signIn(email: email, password: password)
            }
            busy = false
        }
    }
}

struct SettingsView: View {
    @EnvironmentObject private var model: AppModel
    @Environment(\.dismiss) private var dismiss
    @State private var projectId = ""
    @State private var apiKey = ""

    var body: some View {
        NavigationStack {
            Form {
                Section("Firebase project") {
                    TextField("Project id", text: $projectId)
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()
                    TextField("Web API key", text: $apiKey)
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()
                }
                Section("Account") {
                    LabeledContent("Email", value: model.accountEmail.isEmpty ? "Not signed in" : model.accountEmail)
                    Button("Sign out") {
                        model.saveSettings(projectId: projectId, apiKey: apiKey)
                        model.signOut()
                        dismiss()
                    }
                }
                Section("Sync") {
                    Text(model.status.isEmpty ? "No sync yet." : model.status)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                    Text(model.lastSyncText)
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
                Section {
                    Text("These are the same project id and Web API key as on your PC (launcher Settings, Cloud sync). The password is never saved on the phone; only the sign-in token stays on this phone.")
                        .font(.footnote)
                        .foregroundStyle(.secondary)
                }
            }
            .navigationTitle("Settings")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .topBarLeading) {
                    Button("Done") {
                        model.saveSettings(projectId: projectId, apiKey: apiKey)
                        dismiss()
                    }
                }
            }
            .onAppear {
                projectId = model.projectId
                apiKey = model.apiKey
            }
        }
    }
}
