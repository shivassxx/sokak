# Sokak Okey 3D: Unity client design

Date: 2026-12-08. Status: draft, waiting for the user's approval.

## Intent
The user wants the game rebuilt as a real Unity game, not the web game inside an app shell (the Capacitor app on TestFlight today). Players walk their own 3D character around an Üsküdar evening scene and do what they like there. They play 101 Okey and tavla at the kıraathane, take the vapur, shop at the market, and sit on the sahil with tea. The Capacitor app felt "web"; this should feel like a native mobile game.

## Goals (v1)
- A Unity 6.3 LTS game for iOS, shipped as the next build of the **existing App Store app "Sokak Okey"** (bundle id `com.shivassai.sokakokey`). It replaces the Capacitor build in TestFlight. The user decided this on 2026-12-08, to keep one app and the API key and secrets already set up.
- A shared 3D world. Every player has a character, walks it with an on-screen joystick, and sees the others moving in real time.
- Activities in v1:
  - 101 Okey at a table
  - tavla
  - the vapur ride
  - buying at the market
  - sitting on the sahil with tea (the çaycı brings it)
- Everything the user listed is in v1. More comes in later updates.
- It connects to the existing server `wss://okey.shivassai.com` (Colyseus 0.16, `KahvehaneRoom`). Web players and Unity players share the same salons and tables.

## Non-goals (v1)
- An offline bot mode. Approach 2 below, a later update; the design keeps the door open.
- Android. Unity makes it cheap later.
- Rewriting the server or the okey engine.
- The web client. It stays as it is.

## Anti-goals (would make it a failure even if it works)
- Real-money gambling. Play money only, never purchasable (CLAUDE.md).
- Free-text chat. Only preset phrases and emotes (child-safety rules).
- A game that stutters or overheats on a mid-range iPhone.
- Breaking or slowing the user's other services on the VDS. **Milyoner is never stopped.**

## Constraints
- Development happens on the user's Windows Server 2022 VDS:
  - 12 cores, 16 GB RAM, no GPU, ~54 GB free disk.
  - Unity runs mostly in batchmode. Before heavy work, `C:\SokakOkey\service\heavy-mode.ps1 -Mode on` stops game, tiktok, cs1.6, reVC, ShivassClub and okey; `-Mode off` starts them again. MilyonerApi, MilyonerPg and the milyoner site are never touched.
  - Chrome stays closed unless needed.
- iOS builds run on GitHub Actions macOS runners. The App Store Connect Admin API key is already in secrets. TestFlight group "Ekip" has automatic distribution.
- The user tests on an iPhone through TestFlight. I verify with batchmode tests, editor screenshots and headless network clients.
- Assets must be CC0 or commercial-friendly and recorded in `Docs/ThirdPartyAssets.md`.
- The Unity license is the user's (Unity Personal). The user signs in on the VDS and adds the license secrets for CI once.
- Apple review:
  - Simulated gambling and the virtual cigarettes raise the age rating, likely to 17+/18+. The user accepts this: the game is not aimed at 12-year-olds (2026-12-08).
  - If voice chat comes later, it needs report and block.
  - **Virtual cigarettes stay** (user, 2026-12-08): cosmetic, opt-in, with the same health warning as the web.

## Approaches considered
1. **Unity client plus the existing Colyseus server unchanged.** Picked by the user.
   - Rules, bots, money, tables and tavla stay server-authoritative and already tested.
   - The C# state classes are generated from the server schema.
   - Cross-play with web.
   - Cost: no offline play.
2. Approach 1 plus an offline bot mode, with the okey engine ported to C#.
   - Playable without internet.
   - Cost: the rules live in two languages, 1–2 extra weeks, and ongoing sync. Deferred.
3. Unity Netcode or Unity Gaming Services instead of Colyseus.
   - Throws away the server, the engine and the tests, and loses cross-play.
   - Rejected.

## Decided how
- **Engine:** Unity 6.3 LTS (6000.3.x), URP with mobile settings, IL2CPP, iOS 15+, landscape only.
- **Networking:**
  - Colyseus Unity SDK, the version that matches server 0.16.
  - C# schema classes generated with `schema-codegen` from `apps/server/src/rooms/*Schema.ts`.
  - Reuse the message names in `packages/shared`.
  - Server changes only where the Unity client needs something the web client gets another way. Each change is recorded in Decisions.
- **Input:**
  - Input System with an on-screen joystick.
  - One context button, the same logic as `contextAction` today: Otur, Kalk, Bin, İn, Al, Çaycı.
  - Camera drag, and keyboard for editor testing.
- **Camera:** a Cinemachine third-person follow. It moves to a table view when the player sits.
- **UI:**
  - uGUI for in-world HUD and the okey and tavla boards.
  - TextMeshPro with a Turkish-capable font (ğ ş ı İ).
  - The look follows the chosen iOS style "Gün Batımı Sahil" (warm sunset, frosted panels).
- **World:**
  - Rebuilt in Unity. Today's world is mostly built in Three.js code, so it cannot be imported.
  - Existing glTF characters (Rocketbox, MIT) and textures are imported.
  - Baked lighting for the summer evening, lamps, one realtime directional light with short shadow distance, and LODs.
- **Project layout:** `apps/unity/` in this repo.
  - Unity `Library/` is git-ignored.
  - Scripts live under `Assets/Scripts/<Area>`.
  - Edit-mode and play-mode tests run in batchmode.
- **CI:**
  - `unity-ios-testflight.yml`. Unity on a GitHub runner (game-ci) exports the Xcode project; the macOS job archives it unsigned and exports and uploads it with the Admin key, the same path that works today.
  - It needs Unity license secrets, which the user adds.
- **Ads:** none in v1 (my call). The LevelPlay skill is installed. Where ads go, and the child-safe settings, are a separate decision.

## Milestones
1. **Skeleton.**
   - Install Unity and the license; the project and CI work.
   - The app connects to `okey.shivassai.com` and joins a salon; TestFlight build 1.
2. **World and walking.**
   - Blockout of the kıraathane, street and sahil.
   - Your character walks; other players are shown interpolated.
3. **Okey.** Sit at a table and play a full 101 hand against bots and players, with every board action the web has.
4. **Activities.** Tavla, the vapur ride, the market, the sahil with tea and çaycı, and emotes and quick chat.
5. **Profile and economy UI.** Wallet, missions, achievements, wardrobe and friends.
6. **Art and performance pass.**
   - Realistic materials and lighting.
   - 60 fps target on iPhone 11 and later; App Store metadata.

## Left to the builder
- Exact asset choices.
- Component structure.
- Netcode interpolation details.
- UI layouts within the chosen style.
- Test split.
