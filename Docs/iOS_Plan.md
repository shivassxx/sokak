# iOS release plan (agreed with the user, 2026-12-06)

## Decisions (Q&A with the user)
| Topic | Decision |
|---|---|
| Engine / app shell | Keep the Three.js web client; ship it to iOS inside **Capacitor** (WKWebView). Swift native was discussed and dropped (no Mac, 2–4 months, no code shared with the web). |
| Build & upload | **GitHub Actions macOS runner** builds the Xcode project and uploads to **TestFlight**. No Mac needed. The user installs builds on their iPhone from TestFlight. |
| User has | Apple Developer account, iPhone, a VDS for the server. No Mac. |
| Orientation | Landscape only. |
| Visual style | Stylized realistic: realistic proportions and textures, light enough for 60 fps on a mid-range iPhone. |
| Assets to remake | Everything: characters, kıraathane, okey tiles and racks, sahil and surroundings. |
| Asset source | AI 3D generation through the user's connected **Higgsfield** account (credits; a cost estimate is shown before each batch). |
| Game structure on mobile | Simplified: **the kıraathane hall + a short sahil strip** in front of it. No street, market, vapur ride or wide open world in the app. |
| UI | A **new mobile UI**, "vivid game UI": bright colours, big buttons, animated rewards. |
| Server | Unchanged (Colyseus, authoritative, hidden hands). The app connects to the user's VDS over wss. |

## Phases
1. **AI 3D pilot.** Generate 3 sample models (okey table with racks, a tea glass on a saucer, one character), pack them (meshopt + WebP, the existing `pack-props.mjs` pipeline), place them in the game and judge quality, polygon count and texture size on a phone-sized render. Go/no-go for the AI route.
2. **Asset production.** Model list in batches with a cost estimate per batch:
   - Characters: 4–6 player looks, the çaycı, 2–3 regulars. Risk: AI meshes come unrigged. They must be rigged to the existing Bip01/mocap skeleton (auto-rig) or the characters stay on the Rocketbox rigs with AI-made clothing/textures. Decided after the pilot.
   - Kıraathane: shell (walls, floor, ceiling stay code-built with PBR textures, cheaper and lighter), okey table, chair, çay ocağı counter, semaver, çaydanlık, tea glass, lanterns, plants, decor.
   - Okey tiles and racks: the rack from AI; the tiles stay code-built (numbers must be crisp), with a new tile texture.
   - Sahil strip: ledge, benches, lamp post, simitçi cart, Kız Kulesi (backdrop), gull, the sea.
3. **Mobile world.** The hall + short sahil only; landscape; touch controls; mobile quality tier tuned for iPhone (texture sizes, shadows, no Water2).
4. **New mobile UI.** Lobby, HUD, okey board (rack, discard, draw, open hand, hint), results, shop/wardrobe, friends. Big touch targets, safe areas (notch, home bar).
5. **iOS shell.** Capacitor 8 (Node 22) `ios/` project, landscape-only, microphone usage text (voice chat), app icon and splash, invite links to the public site, server URL from the VDS.
6. **Build pipeline.** GitHub Actions workflow on macOS: build web → `cap sync ios` → `xcodebuild archive` → upload to TestFlight. Needs repository secrets the user adds: App Store Connect API key (issuer id, key id, .p8), team id, and the signing setup (automatic signing via the API key).
7. **App Store.** Screenshots, description (Turkish), age rating (simulated gambling with play money → the highest rating; voice chat; cosmetic virtual cigarettes), privacy labels (no account, an anonymous device token), review notes.

## What only the user can do (account-bound)
- Create the app record in App Store Connect and an API key; add it as GitHub secrets.
- Deploy the server to the VDS (Docs/Deploy.md) and give the wss/https address.
- Approve each Higgsfield batch (credits).
- Install TestFlight builds on the iPhone and report what looks wrong.
- Submit for review.
