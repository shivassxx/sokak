# Unity M1: Skeleton Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (the user chose native execution, no subagents). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Unity 6.3 iOS app that connects to `wss://okey.shivassai.com` and joins a kahvehane salon. It is built by CI and lands in TestFlight as a new build of "Sokak Okey".

**Architecture:**
- A Unity project in `apps/unity`.
- C# state classes generated from the server's Colyseus schema.
- A small `Sokak.Net` layer (device token, join).
- A boot scene that shows the connection state.
- GitHub Actions: game-ci exports the Xcode project on Linux; the macOS job archives it unsigned and uploads it with the existing Admin API key.

**Tech Stack:** Unity 6000.3.30f1 (URP), Colyseus Unity SDK 0.16.x, `@colyseus/schema` 3.0.76 codegen, Unity Test Framework, game-ci/unity-builder v4, Xcode on macos-26.

**Spec:** `Docs/superpowers/specs/2026-12-08-unity-3d-design.md`

## Global Constraints
- The bundle id is `com.shivassai.sokakokey`. The app name is "Sokak Okey". Landscape only, iPhone only, minimum iOS 15, IL2CPP, arm64.
- The server URL defaults to `wss://okey.shivassai.com`. Room name: `kahvehane` (`KAHVE_ROOM`). Server Colyseus 0.16.26, schema 3.0.76.
- In-game text is Turkish; code, comments and Docs are English.
- **Never stop** MilyonerApi, MilyonerPg or the milyoner IIS site. Before heavy Unity work, run `C:\SokakOkey\service\heavy-mode.ps1 -Mode on`, and `-Mode off` after.
- `SokakOkey` must be running for tests that hit the server.
- The user does the license sign-in and adds the secrets (`UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`). Never type passwords or license content myself.
- Commit `Assets/`, `Packages/` and `ProjectSettings/` only. `Library/`, `Temp/`, `Logs/`, `UserSettings/` and `Builds/` are git-ignored.
- CFBundleVersion is `1000 + github.run_number`, so it stays above the Capacitor builds (1–4).

## Review Focus
1. The server is unreachable or the salon is full: the boot screen shows "Sunucuya bağlanılamadı" and a "Tekrar dene" button, never a frozen screen. Covered by a test in Task 4.
2. The app restarts: the same device token comes back, so the wallet follows the player. Covered by a test in Task 3.
3. A Turkish nickname ("Çağrı Şen") goes through the join options unchanged. Covered by a test in Task 3.
4. A CI build number collides with an existing TestFlight build: the build number rule is pinned in the Task 5 workflow and checked in its verification step.
5. Schema drift: the server schema changes but the C# classes don't. The codegen script plus a field-presence test in Task 2.

---

### Task 1: Install Unity and activate the license

**Files:** none in the repo. Record the install paths in `Docs/SessionLog.md` in Task 6.

- [ ] **Step 1:** Run `heavy-mode.ps1 -Mode on`. Expected: milyoner shows Running and free RAM is ≥ 8 GB.
- [ ] **Step 2:** Download and install, silently, from Unity's CDN:
  - `UnityHubSetup-x64.exe`
  - `UnitySetup64-6000.3.30f1.exe` into `C:\Unity\6000.3.30f1`
  - `UnitySetup-iOS-Support-for-Editor-6000.3.30f1.exe`
- [ ] **Step 3:** Verify. Run `"C:\Unity\6000.3.30f1\Editor\Unity.exe" -version`. Expected: `6000.3.30f1`.
- [ ] **Step 4:** Open Unity Hub. The **user** signs in and activates Unity Personal.
- [ ] **Step 5:** Verify. Run Unity `-batchmode -quit -logFile -` with no project. Expected: the log shows no license error.
- [ ] **Step 6:** Run `heavy-mode.ps1 -Mode off`.

### Task 2: Project and generated schema

**Files:**
- Create: `apps/unity/` (URP project), `apps/unity/.gitignore`
- Create: `apps/unity/Assets/Editor/BuildScript.cs`
- Create: `apps/unity/Assets/Scripts/Net/State/*.cs` (generated)
- Modify: `apps/server/package.json`. Add the script `"gen:unity-schema": "schema-codegen src/rooms/kahveSchema.ts --csharp --namespace Sokak.Net.State --output ../unity/Assets/Scripts/Net/State"`.
- Test: `apps/unity/Assets/Tests/Editor/ProjectSettingsTests.cs`, `SchemaTests.cs`

**Interfaces:**
- Produces:
  - `Sokak.Editor.BuildScript.ExportIOS()`: a static method for `-executeMethod`. It writes the Xcode project to `Builds/iOS`.
  - Namespace `Sokak.Net.State` with `KahveState`, `KPlayer`, `KTable`, `TTable`.

- [ ] **Step 1:** Create the project: `Unity.exe -batchmode -quit -createProject apps/unity`, then add the URP package. The `.gitignore` follows the Global Constraints.
- [ ] **Step 2: Write failing tests.**
  - `ProjectSettingsTests.BundleIdIsSokakOkey`: asserts `PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS) == "com.shivassai.sokakokey"`.
  - `LandscapeOnly`: `defaultInterfaceOrientation == LandscapeLeft` or AutoRotation with portrait disabled.
  - `MinIos15`: `PlayerSettings.iOS.targetOSVersionString == "15.0"`.
  - `SchemaTests.KPlayerHasServerFields`: reflection finds the fields `id, name, avatar, money, table, seat, tavla, aboard`.
- [ ] **Step 3:** Run `Unity.exe -batchmode -runTests -testPlatform EditMode -projectPath apps/unity -testResults Logs/edit.xml`. Expected: FAIL (bundle id is the default, schema types are missing).
- [ ] **Step 4:** Set the PlayerSettings: bundle id, product name "Sokak Okey", landscape, iOS 15, IL2CPP, arm64. Run `pnpm --filter @sokak/server gen:unity-schema`. Write `BuildScript.ExportIOS()`; it uses `BuildPipeline.BuildPlayer` with scenes from EditorBuildSettings and target iOS.
- [ ] **Step 5:** Run the tests again. Expected: all PASS.
- [ ] **Step 6:** Commit with the message "Unity: project, iOS settings, generated Colyseus schema".

### Task 3: Device token and join

**Files:**
- Modify: `apps/unity/Packages/manifest.json`. Add `"io.colyseus.sdk": "https://github.com/colyseus/colyseus-unity-sdk.git#0.16"`. Pin the latest 0.16.x tag once it is verified.
- Create: `apps/unity/Assets/Scripts/Net/DeviceToken.cs`, `JoinOptionsBuilder.cs`, `KahveConnection.cs`, `ServerConfig.cs`
- Test: `apps/unity/Assets/Tests/Editor/DeviceTokenTests.cs`, `JoinOptionsTests.cs`, `apps/unity/Assets/Tests/Runtime/JoinServerTests.cs`

**Interfaces:**
- Produces:
  - `DeviceToken.Get(): string`: 32 lowercase hex characters, kept in PlayerPrefs under `"sokak.device"`.
  - `JoinOptionsBuilder.Build(string name, string device, int avatar): Dictionary<string, object>` with the keys `name`, `device` and `avatar`.
  - `ServerConfig.Url`: defaults to `"wss://okey.shivassai.com"`; can be overridden with the PlayerPrefs key `"sokak.server"`.
  - `KahveConnection.JoinAsync(string name): Task<ColyseusRoom<KahveState>>`: calls `JoinOrCreate("kahvehane", options)`.

- [ ] **Step 1: Write failing tests.**
  - `DeviceToken_IsHex32`: matches regex `^[0-9a-f]{32}$`.
  - `DeviceToken_IsStableAcrossCalls`: two `Get()` calls return the same value, also after `PlayerPrefs.Save()`.
  - `JoinOptions_KeepsTurkishName`: `Build("Çağrı Şen", t, 0)["name"] == "Çağrı Şen"`.
  - Play-mode `JoinServerTests.JoinsLocalSalon`: uses `ServerConfig` overridden to `ws://127.0.0.1:2567`, then `JoinAsync("Test")`. Within 10 s, `room.State.players.Count >= 1` and the player with key `room.SessionId` has `name == "Test"`.
- [ ] **Step 2:** Run the edit-mode and play-mode tests. Expected: FAIL (the types don't exist).
- [ ] **Step 3:** Implement the four classes. Generate the token with `System.Security.Cryptography.RandomNumberGenerator`.
- [ ] **Step 4:** Run them again. Expected: PASS. The play-mode test needs the `SokakOkey` service running.
- [ ] **Step 5:** Commit with the message "Unity: device token and kahvehane join".

### Task 4: Boot scene

**Files:**
- Create: `apps/unity/Assets/Scenes/Boot.unity`, `apps/unity/Assets/Scripts/UI/BootScreen.cs`
- Test: `apps/unity/Assets/Tests/Runtime/BootScreenTests.cs`

**Interfaces:**
- Consumes: `KahveConnection.JoinAsync`.
- Produces: `BootScreen` with `enum BootState { Connecting, Joined, Failed }`, `BootState State { get; }` and `string StatusText { get; }`.

- [ ] **Step 1: Write failing tests.**
  - `ShowsSalonWhenJoined`: against the local server. `State == Joined`, and `StatusText` contains the salon name and "kişi kahvede".
  - `ShowsRetryWhenServerDown`: uses `ServerConfig` set to `ws://127.0.0.1:1`. Within 10 s, `State == Failed`, `StatusText == "Sunucuya bağlanılamadı"`, and the "Tekrar dene" button is active.
- [ ] **Step 2:** Run the tests. Expected: FAIL.
- [ ] **Step 3:** Build the scene:
  - a camera, a uGUI canvas (TextMeshPro, LiberationSans with Turkish glyphs), a status label and a retry button.
  - Name: `PlayerPrefs "sokak.name"`, falling back to `"Misafir" + 4 digits`.
  - Make Boot the only scene in the build settings.
- [ ] **Step 4:** Run the tests again. Expected: PASS.
- [ ] **Step 5:** Commit with the message "Unity: boot scene shows the salon or a retry".

### Task 5: CI to TestFlight

**Files:**
- Create: `.github/workflows/unity-ios-testflight.yml`, `apps/unity/ExportOptions.plist` (a copy of `apps/client/ios/App/ExportOptions.plist`)

- [ ] **Step 1:** (Ruled 2026-12-08: game-ci cannot activate Unity Personal; the export runs on the VDS via `publish-ios-export.ps1` and the workflow downloads it. See Decisions.) Write the workflow. It runs on `workflow_dispatch` only.
  - **Job `export`** (ubuntu-latest):
    - `game-ci/unity-builder@v4` with `projectPath: apps/unity`, `targetPlatform: iOS`, `unityVersion: 6000.3.30f1`, `buildMethod: Sokak.Editor.BuildScript.ExportIOS` and the secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`.
    - Upload `apps/unity/Builds/iOS` as an artifact.
  - **Job `testflight`** (macos-26, needs `export`):
    - Download the artifact and write the key.
    - `xcodebuild archive -project Unity-iPhone.xcodeproj -scheme Unity-iPhone` with `CODE_SIGNING_ALLOWED=NO`, `DEVELOPMENT_TEAM`, `PRODUCT_BUNDLE_IDENTIFIER=$IOS_BUNDLE_ID` and `CURRENT_PROJECT_VERSION=$((1000 + run_number))`.
    - `-exportArchive` with the Admin key, the same path as `ios-testflight.yml`.
- [ ] **Step 2:** Validate the YAML locally with `python -c "import yaml,sys;yaml.safe_load(open(sys.argv[1]))"`. Expected: no error, and `CURRENT_PROJECT_VERSION` uses `1000 +`.
- [ ] **Step 3:** Commit and push to `main`. The user adds the three Unity secrets; I show them the `.ulf` path.
- [ ] **Step 4:** Start the run and follow it. Expected: success, and build 1001 appears in TestFlight. On the phone, the app shows "kişi kahvede".

### Task 6: Docs checkpoint

- [ ] Update the docs:
  - `Docs/Decisions.md`: same App Store app, build numbers from 1000, cigarettes stay, Unity paths.
  - `Docs/iOS_Build.md`: the Unity secrets section.
  - `Docs/SessionLog.md` and `Docs/Roadmap.md` (Unity M1 done).
- [ ] Commit and push.
