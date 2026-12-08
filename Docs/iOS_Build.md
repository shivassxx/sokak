# iOS build: Capacitor shell + TestFlight from GitHub Actions

The iOS app is the web client (`apps/client`) inside a Capacitor 8 shell (`apps/client/ios`, Swift Package Manager, no CocoaPods). No Mac is needed: `.github/workflows/ios-testflight.yml` builds on a GitHub macOS runner and uploads to TestFlight.

## What is in the repo
- `apps/client/capacitor.config.ts`: app id `com.sokak.okey` (default), name "Sokak Okey", `webDir: dist`.
- `apps/client/ios/App`: Xcode project. Info.plist: landscape only, iPhone only (`TARGETED_DEVICE_FAMILY = 1`), status bar hidden, microphone text for voice chat (Turkish), `ITSAppUsesNonExemptEncryption = false` (no export-compliance question on each build), iOS 15+.
- `apps/client/ios/App/ExportOptions.plist`: App Store Connect export with direct upload; the team id is filled in by CI.
- Client: `VITE_SERVER_URL` (wss address of the VDS) is baked into the app build; `VITE_PUBLIC_URL` makes invite links point to the public website instead of `capacitor://localhost`.
- The web build is not committed (`ios/App/App/public` is git-ignored); CI runs `cap sync ios`.

## One-time setup (user, account-bound)
1. **App record:** App Store Connect → Apps → + → New App. Platform iOS, name (e.g. "Sokak Okey"), primary language Turkish, bundle id: register it first under Certificates, Identifiers & Profiles → Identifiers (explicit, e.g. `com.sokak.okey`; any id works if it matches the `IOS_BUNDLE_ID` variable below).
2. **API key:** App Store Connect → Users and Access → Integrations → App Store Connect API → Team Keys → + , role **Admin** (App Manager is not enough: cloud-managed distribution signing needs Admin). Note the **Key ID** and **Issuer ID**, download the `.p8` once.
3. **Team id:** developer.apple.com → Account → Membership details → Team ID.
4. **GitHub secrets** (repo → Settings → Secrets and variables → Actions → Secrets):
   - `APP_STORE_CONNECT_KEY_ID`
   - `APP_STORE_CONNECT_ISSUER_ID`
   - `APP_STORE_CONNECT_KEY_P8`: the whole text of the `.p8` file, BEGIN/END lines included
   - `APPLE_TEAM_ID`
5. **GitHub variables** (same page → Variables):
   - `SOKAK_SERVER_URL`: `wss://okey.shivassai.com` (live on the Windows VDS, see `Docs/Deploy.md`; the app cannot reach a server on the local network). Also set `SOKAK_PUBLIC_URL` = `https://okey.shivassai.com`
   - `SOKAK_PUBLIC_URL`: e.g. `https://okey.example.com/` (for invite links)
   - `IOS_BUNDLE_ID`: only if it is not `com.sokak.okey`
6. The workflow must be on the **default branch** (`main`) for the "Run workflow" button to appear; merge this branch (or at least the workflow file) into `main` first.

## Each build
GitHub → Actions → **iOS TestFlight** → Run workflow → pick the branch. About 10–20 minutes. Build number = the workflow run number, version = `MARKETING_VERSION` in the Xcode project (1.0). When Apple finishes processing (a few minutes to an hour) the build appears in TestFlight; add yourself as an internal tester once, then install from the TestFlight app on the iPhone.

## Local check without a Mac
`pnpm --filter @sokak/client build && cd apps/client && npx cap sync ios` works on Windows (it only copies files); compiling needs the CI runner.

## Unity client builds (`unity-ios-testflight.yml`)
1. On the VDS, stop the heavy services (`C:\SokakOkey\service\heavy-mode.ps1 -Mode on`), then run `apps/unity/publish-ios-export.ps1`. It prints the drop URL; the token lives in `C:\SokakOkey\ci\export-token.txt`. Run `heavy-mode.ps1 -Mode off` afterwards.
2. One time: add the repository secret `UNITY_IOS_EXPORT_URL` with that URL. The App Store Connect secrets are the same as for the Capacitor build.
3. Actions → "Unity iOS TestFlight" → Run workflow. Build number = 1000 + run number.

Re-run step 1 after every Unity change; the workflow always takes the latest drop.

## Not done yet
- App icon and splash are Capacitor's placeholders (fine for TestFlight, must be replaced before App Store review).
- The mobile world and the new mobile UI (iOS plan phases 3–4) are not built; the app runs the current web game as it is (touch controls, quality auto-picked, notch-safe HUD). Checked in a phone-sized landscape browser only; first device test comes with the first TestFlight build.
- App Store texts, screenshots, age rating and privacy labels (phase 7).
