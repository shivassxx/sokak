# Handoff — read this first in a new session (2026-12-06)

Repo `shivassxx/sokak`, branch **`claude/quirky-hamilton-c4mnxp`** (everything below is committed and pushed; last commit `46305f4`). No PR was opened (only on request).

## Working rules (from the user)
- Talk to the user in **Turkish**; code, comments, commits and `Docs/` in English; in-game text Turkish (CLAUDE.md).
- **No subagents for development work** ("limit yiyor"); work in the main session. Never deploy, buy or create accounts on your own.
- Every commit message ends with the `Co-Authored-By` and `Claude-Session` lines of the current attribution reminder. No model names in commits.
- After a milestone: typecheck, build, tests (`pnpm test`, 208 pass), `pnpm check:size`, update `Docs/SessionLog.md`, commit, push.
- Child safety: no free chat, nickname filter, nothing violent (so no weapons in new character packs).
- The user is on **Windows**, has Apple Developer account, iPhone, a VDS, **no Mac**. Their local Node was 18 (Vite needs 22): they must install Node 22 LTS. Admin panel: user `shivass`, password from `SOKAK_OWNER_PASSWORD` (the session dev server used `portfolyo-shots`).

## The game (state)
101 Okey in an Üsküdar kıraathane, Three.js + React client, Colyseus authoritative server, packages `okey`, `shared`, `tavla`. Run: `pnpm install && pnpm dev` (server :2567, client :5173; `?q=high|medium|low`; `SOKAK_TIMERS=fast`). 208 tests, lobby 136 KB gzip, whole client ~10 MB gzip (budget: lobby < 300 KB, total < 60 MB, `scripts/check-size.mjs`).

Done in this long session (see `Docs/SessionLog.md` and `Docs/Decisions.md`):
- Mocap animations (Rocketbox clips, `rb_anims.glb`), slower walking.
- Easier okey: 💡 hint, double-tap discard, "Uyanları işle", short hint texts.
- Realism pass (web): photographic PBR surfaces (`game/surfaces.ts`, triplanar texture arrays), classic kıraathane (plank floor, beams, wainscot, bentwood chairs, brass lanterns), Poly Haven props (`game/propModels.ts`, `public/models/props/*.glb`), café HDRI, photographed clouds, Water2 sea on the high tier (`game/water2.ts`), DRACOLoader, lamp posts, potted plants.
- Positional 3D audio (`audio.ts`: `setListenerPose`, HRTF panner, `tileClack`, gulls, vapur horn).
- Friends, tournament, festivals, tea chain, accessories (earlier).

## Engine decision history
Three.js stays (Unity WebGL/Swift considered and dropped: no Mac, long, nothing shared with web). The 5 MB budget was dropped for realism on web.

## iOS plan (agreed by Q&A; full text in `Docs/iOS_Plan.md`)
- **Capacitor** around the web client; build + upload to **TestFlight with a GitHub Actions macOS runner** (user has no Mac; they must add App Store Connect API key secrets).
- Landscape only; a **new vivid mobile UI**; mobile world = kıraathane hall + short sahil strip (no street/market/vapur ride).
- **Art direction (latest):** fun, colourful **low-poly** RP look for the whole mobile game; web keeps the realistic look.
- Characters: Quaternius **Ultimate Modular Men / Women packs**, every look allowed (fantasy, sci-fi, jokes), weapons removed. World: Quaternius Downtown City MegaKit, Kenney city kits, Poly Pizza, Sketchfab (licence per model); special parts (Kız Kulesi, vapur, simit cart, çay glass) from Sketchfab or a commissioned artist.
- Higgsfield 3D generation was priced (table ≈25 credits, tea glass 38, rigged character 44) but the account has only 6 credits: not used.
- The Capacitor shell now lives in `apps/client/ios` (2026-12-07). Capacitor CLI 9 needs Node ≥ 24; Capacitor 8.6.3 works with Node 22.

## Blockers and next steps
1. quaternius.com, itch.io, OpenGameArt, Poly Pizza, Sketchfab, Poly Haven are **blocked from the cloud container** (only GitHub raw/API works). The user downloads the packs and puts them in `assets/gelen/quaternius-men/`, `quaternius-women/`, `quaternius-city/` (with licence files; glTF preferred). Not downloaded yet.
2. After they arrive: check licence, rig and animations, find a sitting pose (else Mixamo clips retargeted; the user must download Mixamo clips himself, login needed), pick 6–8 looks, load them with `AnimationMixer`, screenshot.
3. Then: low-poly mobile world, new mobile UI (big touch targets, safe areas), App Store texts. **Done 2026-12-07:** Capacitor 8 shell in `apps/client/ios` and `.github/workflows/ios-testflight.yml` (setup in `Docs/iOS_Build.md`; waits for the user's secrets).
4. **Done 2026-12-07:** the new iOS app UI ("Gün Batımı Sahil": `ui/app/*`, app only; see SessionLog). Next for the app: low-poly mobile world and characters once the packs arrive, App Store texts, a real VDS for `VITE_SERVER_URL`.
5. Open web items: parked cars, pigeons and some facades still look toy-like; the realistic web look is not planned further.

## Handy facts
- Asset packing tools lived in `/tmp` (lost when the container was reset): a gltf-transform script that removes Draco, simplifies with meshoptimizer, converts textures to WebP and meshopt-compresses (`pack-props.mjs`). Recreate it if needed (`@gltf-transform/*`, `meshoptimizer@0.22`, `sharp`, `draco3d`).
- Dev helper (lost): start server with `SOKAK_TIMERS=fast`, owner password env var, and vite; the headless swiftshader browser runs game time about 4× slower.
- All assets and licences: `Docs/ThirdPartyAssets.md`.
