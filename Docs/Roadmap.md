# Roadmap

| # | Milestone | Status |
|---|---|---|
| M0 | Foundation — monorepo, strict TS, Vitest, `pnpm dev`, Docs | ✅ done |
| M1 | Movement — greybox mahalle, colliders, third-person, keyboard + touch | ✅ done |
| M2 | Rooms — create/share/join, synced movement, reconnect, wandering bots | ✅ done |
| M3 | Saklambaç rules — state machine + tests, lobby, counting, seeking, HUD | ✅ done |
| M4 | Spotting & sobe — visibility, Gördüm!, race, filtering, hide/seek bots | ✅ done — **First Playable** |
| M5 | Mahalle feel — art, lighting, quick-chat, emotes, SFX, summary | ✅ done (procedural art, see ThirdPartyAssets) |
| M6 | Launch — Docker + Caddy, nickname filter, landing, share, analytics | ✅ done |
| M7 | Quality pass — professional look & deeper gameplay (user request after M6) | ✅ done |
| K1 | 101 Okey rules package (`packages/okey`): tiles, okey/gösterge, melds, opening, işleme, okey swap, scoring, taş çalma, bot AI | ✅ done |
| K2 | Kahvehane server room: public lobby, 6 tables, seating, bets/pot, turn timer, bots, private hands, orders, veresiye, steal/catch fines | ✅ done |
| K3 | Kahvehane client: mode select, 3D kahvehane + çaycı, okey board (rack drag & drop, seri/çift diz, open/lay/işle/swap, steal/accuse), menu, drinks | ✅ done |
| Q2 | Quality pass 2: rigged CC0 characters with painted skins, post-processing tiers, bump-mapped surfaces, rebuilt kıraathane (karo, wainscot, windows + sun, çay ocağı, Thonet chairs, new okey tables, regulars), 3D okey table with animated tiles and an insert-and-slide ıstaka | ✅ done |
| N1 | Night session: bug fixes (camera jitter, stuck bodies, black halos, leaving the venue), modern kıraathane with terrace + 22 tables, Üsküdar sahil with Kız Kulesi, market (virtual items incl. sigara with warning), benches/ledge sitting, lobby (salons, quick play, private salons, invite), persistent device wallet + daily bonus, online leaderboard, opt-in voice chat, çaycı path finding, reload resync | ✅ done |

## 2026-10-07 — okey only
- [x] Saklambaç removed at the user's request; the game is the 101 Okey kahvehane (see `Docs/Decisions.md`).
- [x] Home: pick one of the realistic avatars instead of the cartoon look editor.
- [x] ⚙️ Ayarlar: graphics quality (Düşük / Orta / Yüksek / Otomatik with live fps-based tuning), fps counter, volume.
- [ ] Real-device fps check of the quality tiers (mid-range phone, GTX 1050 Ti).
- [x] Real match streams on the kıraathane TV: owner-managed channels (video/HLS on the 3D screen, embeds in a "📺 Maçı izle" overlay), admins pick a channel; simulated derby kept as the second option.

## 2026-12-08 — Unity client
Spec: `Docs/superpowers/specs/2026-12-08-unity-3d-design.md`.
- [x] U1 Skeleton: Unity project, Colyseus join, boot screen, tests, VDS export + TestFlight workflow.
- [x] U1 first TestFlight build (1001) uploaded on 2026-12-08 (run #1 of `unity-ios-testflight.yml`).
- [x] U2 World and walking (2026-12-08; goes to TestFlight with U3)
- [x] U3 Okey tables with the 101 / normal okey choice (2026-12-08; TestFlight with U2)
- [x] U4 Activities: tavla, vapur, market/simitçi, benches, çaycı, quick chat and emotes (2026-12-08; TestFlight with U5)
- [x] U5 Profile and table UI: taş çalma, seyirci, el sonu tekrarı, quick chat at the table, profile with missions and veresiye (2026-12-08; TestFlight with U4)
- [x] U6 Art and performance.
  - [x] Photo surfaces (Poly Haven CC0) on the world, metre UVs, sunset light, sky, fog, glowing lamps.
  - [x] 60 fps target (iOS defaulted to 30), screen kept awake, one shadow cascade at 1024, no extra realtime lights, SRP Batcher.
  - [x] Realistic Rocketbox characters (the 9 web avatars, chosen avatar honoured) with idle/walk/run, sitting and wave/laugh/dance/point emotes.
  - [x] Hand props for every shop item, fishing (bobber, line, bite hint, catch toast), gulls that dive for a simit; App Store texts in `Docs/AppStore.md`.
- [x] U7 Fix from the 1006 recording (remote avatars and names), Başarımlar screen and okey turnuvası in Unity (2026-12-09; TestFlight build 1007).
- [x] Walk/run cycles kept in place (character drifted off and snapped back; build 1008).
- [x] U8 Dolap (accessories drawn on every player, bought with play money, worn/taken off) and Ahbaplar (ask, accept, decline, end, see a friend's salon and go there) in Unity (2026-12-09).
