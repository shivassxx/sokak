# Unity M3 — Okey tables (101 + normal okey) Implementation Plan

> Executed natively (no subagents, user's request). Steps use checkbox syntax.

**Goal:** Players in the Unity client sit at a kıraathane table, the host picks **101 Okey or normal Okey**, bots fill seats, and the hand is played on a native board — cross-play with the web client on the same server.

**Architecture:** The rules stay server-authoritative in `packages/okey`. Normal okey is a `variant: 'okey'` option of the existing `OkeyGame` (same deck, gösterge, turn, deck-empty and timeout flow), so the room, bots, replay and web keep one code path. The Unity client only renders `KTable.view` JSON + the private `hand` message and sends `OkeyAction`s.

**Tech stack:** TypeScript (okey engine, Colyseus server, React web), Unity 6.3 C# (uGUI), Vitest, Unity Test Framework.

**Spec:** user request 2026-12-08 ("oyuncu masaya oturunca normal okey mi 101 okey mi diye seçenek sunulsun") + `Docs/superpowers/specs/2026-12-08-unity-3d-design.md` (M3).

## Global Constraints
- No GPL / unlicensed code: okeycase (GPL-3.0) is used for ideas only, never copied.
- Server authoritative; a hand is sent only to its owner.
- In-game text Turkish; code/docs English.
- Play money only. No free-text chat.
- Normal okey is tekli only (eşli and taş çalma are 101 house rules).

## Normal okey rules (clean-room, recorded in Decisions.md)
- 14 tiles each, dealer 15 and discards first. Draw from deck or take the left player's top discard, then discard. No melds on the table, no işlek, no "use the left tile" rule.
- Finish (`finish {tile}`): during your play phase, put `tile` face down; the other 14 must split into runs/sets (≥ 3) or be 7 identical pairs (okey = wild).
- Scores are penalty points (lowest total wins, same as 101): others +2; ×2 when the finishing tile is an okey, ×2 when finished with 7 pairs. Showing the gösterge twin on the first turn: −1. Deck runs out: only gösterge points.

## Review Focus
- A finish with two jokers, or an ace-high run (12-13-1), must be accepted; 13-1-2 rejected.
- 101-only actions (open/lay/add/swap/steal/accuse) are refused in normal okey with a Turkish error.
- Timer/bot autoPlay in normal okey never gets stuck (no takenFromLeft rule).
- A web player at a normal-okey table can draw, discard and finish.
- Unity board survives a reconnect/resync (hand re-sent) and table reset to `open`.

---

### Task 1: Normal okey engine
**Files:** `packages/okey/src/tiles.ts` (`canFinish`), `game.ts` (`variant`), `ai.ts` (bot), test `packages/okey/test/normal.test.ts`.
**Produces:** `GameOptions.variant?: '101' | 'okey'`; `OkeyGame.variant`; `canFinish(tiles: number[], ctx): 'series' | 'pairs' | null`; `OkeyGame.finishHand(seat, tile): Result`; `PublicView.variant`; `BotAction | { type: 'finish'; tile }`; `NORMAL_FINISH_POINTS = 2`.
- [ ] Tests: deal 15/14; canFinish runs+sets, 7 pairs, jokers, ace-high, rejects; finishHand scoring ×1/×2/×4; 101 actions refused; gösterge −1; discard with taken left allowed; bot finishes a winning hand; bot plays a full seeded hand to the end.
- [ ] Implement, `pnpm --filter @sokak/okey test` green, commit.

### Task 2: Server variant + action
**Files:** `apps/server/src/rooms/kahveSchema.ts` (`KTable.variant = '101'`), `KahvehaneRoom.ts` (configure `m.variant`, dealHand, `finish` action, bot `finish`, no bot steal in okey), `packages/shared/src/kahveProtocol.ts` (`TableConfigMsg.variant`, `OkeyAction finish`), server test.
- [ ] Test: host sets `variant:'okey'` → `table.variant==='okey'`, `partners` forced false, hands 15/14 on start; bot-filled table finishes hands.
- [ ] Implement, regenerate Unity schema (`pnpm --filter server gen:unity-schema`), server tests green, commit.

### Task 3: Web minimal support
**Files:** `apps/client/src/ui/okey/OkeyBoard.tsx`, `apps/client/src/ui/kahve/KahveScreen.tsx`.
- [ ] Host config shows "101 Okey / Okey"; normal okey board hides open/lay/işle/çal/hile and shows "Bitir" (selected tile). Typecheck + build + client tests, commit.

### Task 4: Unity okey model (pure C#)
**Files:** `apps/unity/Assets/Scripts/Okey/OkeyTiles.cs`, `TableView.cs`, `Rack.cs`, `OkeyNet.cs`; tests `Assets/Tests/Editor/OkeyTests.cs`.
**Produces:** `Tile.Face(id)`, `TableView.Parse(json)`, `Rack` (slots with gaps, `Sync(tiles)`, `Move(from,to)`, `SortSeries`, `SortPairs`, `Groups()`), `OkeyNet` (Sit, Stand, Config(variant,bet,hands), Start, FillBots, Act(dict)).
- [ ] EditMode tests first (faces, view parse incl. `variant`, rack sync keeps order, sort, groups split on gaps), then code.

### Task 5: Unity table + board UI
**Files:** `Assets/Scripts/Okey/TableUi.cs`, `OkeyBoardUi.cs`, `SeatCamera.cs`; `ProjectSetup.cs` wiring; tests.
- [ ] Near a table: "Otur". Seated host at an open table: mode choice **"101 Okey" / "Normal Okey"**, bet, hands, "Botlarla Başla". Board: rack (tap-select, tap-move, Seri/Çift diz), deck/left tiles, discard piles, gösterge, turn timer, actions (Çek, Al, Geri koy, At, Aç, İndir, İşle, Okey al, Bitir, Göster, Çal, Hile var), errors, hand-end scores; "Kalk".
- [ ] PlayMode test vs local server: sit, choose normal okey, fill bots, start, the local player draws + discards via the UI layer; a 101 table also starts.

### Task 6: Checkpoint + TestFlight (M2+M3)
- [ ] All tests, Decisions/Roadmap/SessionLog, commit + push; `heavy-mode on` → `publish-ios-export.ps1` → `heavy-mode off`; run "Unity iOS TestFlight" (build 1003).
