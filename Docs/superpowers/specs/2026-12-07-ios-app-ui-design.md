# iOS app UI: "Gün Batımı Sahil" — design

Status: draft for the user's approval (2026-12-07).
Mockups: design canvas "Sokak Okey — mobil arayüz ve font örnekleri", artboard **3 · Gün Batımı Sahil** (https://claude.ai/artifact/9brCBP5Uc67efKs4RYQCiE).

## Intent
The iOS app currently runs the web client unchanged: about 20 buttons in the game HUD, a long scrolling home page and a separate lobby step. On a landscape phone this looks crowded and not like a mobile game. The user wants the app to look like a polished iOS game with **as few buttons as possible**, and a new font and text style for the home page and buttons. They picked style 3 "Gün Batımı Sahil": Fredoka, frosted-glass buttons, peach-pink-purple palette, calm and soft.

## Goals
- In the iOS app: a new home screen and a new in-game HUD in the "Gün Batımı Sahil" style.
- In-game: **4 buttons + the move stick** on screen (profile card, menu, emotes, one context action). Mic toggle only while voice chat is on.
- Every existing feature stays reachable (nothing is removed, only moved behind those 4 entry points).
- Home: one big "Oyna" and a small "Özel masa"; profile and money on top; no long form.

## Non-goals
- **The web version does not change** (user's choice, option 3 of 3): web home, lobby and HUD stay exactly as they are, on desktop and on phone browsers.
- No new 3D art, no new game features, no change to the server.
- The okey and tavla table screens keep their layout this round (see "Left to the builder").

## Anti-goals
- A feature that becomes unreachable in the app.
- The web lobby download growing (lobby budget 300 KB gzip, now 136 KB): app-only code and the font must not land in the web entry chunk.
- Buttons under the notch or home bar, or touch targets under 44 px.

## Constraints
- One client codebase (Vite + React); the app is the same build inside Capacitor 8. The new UI is chosen at runtime.
- Landscape iPhone, safe areas (notch left/right), `env(safe-area-inset-*)`.
- In-game text Turkish; child-safety rules unchanged (no free chat: emotes and preset phrases only).
- Fredoka is OFL (Google Fonts); bundle it from `@fontsource/fredoka` (latin + latin-ext only), record it in `Docs/ThirdPartyAssets.md`.

## Approaches considered
1. One new UI everywhere (web + app). Simplest code, but changes the web for everyone.
2. Minimal UI on phones, wide UI on desktop, new style on both. Two HUDs to maintain.
3. **New UI only in the iOS app, web untouched.** ← chosen by the user. Trade-off: two UIs to keep in step when a feature is added (the app UI must get an entry for it), and phone-browser players keep the old look; in return the web carries zero risk.

## Decided
**App mode switch.** `isAppUi()` is true inside Capacitor (`location.protocol === 'capacitor:'`) or with `?app=1` in dev (to work on it in a browser). In app mode, `App.tsx` renders the new home and the game renders the new HUD; the old components stay for the web. App-only components and the Fredoka CSS are loaded with dynamic `import()` so the web entry chunk does not grow.

**Style tokens** (from the mockup): font Fredoka 500/600/700; glass = `rgba(255,255,255,.28)` + `backdrop-filter: blur(12px)` + 1.5 px white 70 % border; accent rose `#b4436c`; ink `#4a2340`; solid white primary button with rose text and soft shadow; round shapes (pills and circles). Kept in one CSS file for the app (`app.css`), class prefix `app-`.

**Home screen (app).**
- Top left: profile card (avatar circle with level, name, level title). Tap → profile sheet.
- Top centre: money pill with "+" (opens the existing veresiye/credit info if money is low, else the wardrobe shop; see builder notes).
- Top right: settings (existing settings panel, restyled).
- Centre: "Sokak Okey" title, one short line under it.
- Bottom: **Oyna** (= quick join, today's "Hızlı oyna") and **Özel masa** (sheet: create a private table or pick an open salon from the list).
- First launch only: a short sheet asks for the nickname and character (existing name filter and character list); afterwards these live in the profile sheet.
- The separate lobby page is skipped in the app: Oyna joins directly.

**In-game HUD (app).**
1. Profile card, top left: level + money. Tap → profile sheet with tabs: Görevler, Başarımlar, Dolap, Arkadaşlar, En zenginler.
2. Menu, top right. Sheet header: salon name + day clock. Items: Masalar, Turnuva, Davet et, Sesli sohbet (on/off), Ayarlar, Çık.
3. Emotes, bottom right (small round). Opens a ring/sheet: el salla, gül, dans, göster + the preset quick-chat phrases.
4. Context action, bottom right (big round, white): shows one action for where you are: Otur (near a table), İn (on the vapur), Veresiye yaz (money < 50), otherwise Çaycı! (opens the tea menu).
- Mic button appears next to the emotes only while voice chat is on.
- The move stick stays as today (bottom left). The table prompt pill ("1. masa · 2/4 kişi") stays in the bottom centre.
- Hidden in the app HUD: the "En zenginler" corner panel (moved to the profile sheet), the label texts.

**Sheets.** One shared bottom-sheet component (glass, rounded top, drag or tap outside to close) hosts the existing panels (missions, achievements, wardrobe, friends, tables, tournament, voice, settings, tea menu) without rewriting their logic; they get app styling through the `app-` scope.

## Left to the builder (my calls, can be changed)
- The money "+" opens the wardrobe/shop for now (there is no real purchase; in-app purchases are a later decision).
- Okey/tavla table screens: only font and colours switch to the app style; layout unchanged. A table-screen redesign is a separate step.
- The "Bağlantı koptu…" reconnect notice shows as a glass pill in the top centre of the HUD.
- "Davet et" keeps sharing the public web link (`VITE_PUBLIC_URL`); opening invites straight in the app (universal links) is later work.
- Toasts, announcement banner and achievement pop-ups: restyled, positions unchanged.
- Exact sheet animation and the emote ring shape follow the mockup's softness; no new sounds.

## Done when
- In the app build (and `?app=1` in a browser at 844×390 and 750×390), home and HUD match the mockup's structure and style; every old HUD feature is reachable within two taps.
- The web build is unchanged (same screens; lobby chunk still ≈136 KB gzip).
- Typecheck, build, 208+ tests, `check:size` pass; a browser check of: first launch → name → Oyna → walk → sit → each sheet opens → leave.
