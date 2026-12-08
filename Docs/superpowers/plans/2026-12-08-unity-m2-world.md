# Unity M2: World and Walking Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (the user does not want subagents). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** After joining, the player is in a 3D blockout of the kıraathane, street and sahil. They walk their own character with an on-screen joystick, and see every other player (web or Unity) walking in real time.

**Architecture:**
- The server stays authoritative and unchanged. The client sends one input per 50 ms step (`'i'`) and gets `'s'` snapshots at 20 Hz.
- The local player is predicted with a C# port of `packages/shared/src/physics.ts` and reconciled against `me` and the ack in each snapshot. This is exactly what the web client does (`Game.reconcile`).
- Other players are drawn from a 100 ms interpolation buffer.
- The world layout is not written twice. A Node script exports `KAHVE_OBJECTS` and the key points as JSON, and Unity builds the blockout and colliders from it. The same script writes golden physics traces that the C# port must reproduce.

**Tech Stack:** Unity 6000.3.30f1 (URP), Input System, Cinemachine 3, Colyseus Unity SDK 0.16.9, tsx + vitest for the export script.

**Spec:** `Docs/superpowers/specs/2026-12-08-unity-3d-design.md` (milestone 2). The M1 plan is `Docs/superpowers/plans/2026-12-08-unity-m1-skeleton.md`.

## Global Constraints
- Server, protocol and `packages/shared` behaviour stay unchanged. Only the export script is added.
- Message names come from `packages/shared/src/protocol.ts`: input `'i'` {s, mx, mz, j, c, y, r}, snapshot `'s'` {t, a, me, p}, teleport `'tp'` {x, y, z, yaw}.
- Physics constants and step come from `physics.ts`: `SIM_DT = 0.05`, radius 0.35, walk 3.4, sprint 5.6. Use doubles in C#, as JS does.
- World units are the same as the web's: metres, Unity x = web x, Unity z = web z, y up. Web yaw goes to Unity rotation as `Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0)`. Check the sign against the web's forward vector in Task 4.
- Turkish in-game text; no free-text chat.
- Heavy Unity runs: `heavy-mode.ps1 -Mode on` before and `-Mode off` after. Never touch milyoner.
- **No TestFlight upload at the end of M2.** Uploads go in pairs (M2+M3), per the user's 2026-12-08 decision.
- Characters are placeholders in M2: a capsule tinted by `KPlayer.color`, with a name plate. The Rocketbox avatars come in M6.

## Review Focus
1. **Seated or aboard players** (snapshot flag bit2 = seated, bit3 = aboard; deck coordinates). Expect seated players drawn at their seat, and aboard players hidden until M4 adds the vapur, never drawn at deck coordinates as if world ones. Test: `RemotePlayersTests.AboardPlayerIsHidden`.
2. **A hitch** (the app is backgrounded, then 3 s pass). Expect the predictor to send at most 10 catch-up steps and the local body to snap to the server, not to fling. Test: `PredictorTests.LongFrameCapsSteps`.
3. **Teleport `'tp'`** (sitting down, standing up, admin). Expect pending inputs to be dropped and the body placed exactly there. Test: `PredictorTests.TeleportClearsPending`.
4. **A player leaves.** Their capsule and name plate are destroyed. Test: `RemotePlayersTests.LeftPlayerIsRemoved`.
5. **Joystick under the notch or home indicator.** The joystick stays inside `Screen.safeArea`. Test: `HudTests.JoystickInsideSafeArea`.

---

### Task 1: World and physics export (Node)

**Files:**
- Create: `packages/shared/scripts/exportUnity.ts`. It writes:
  - `apps/unity/Assets/Resources/World/kahve.json`
  - `apps/unity/Assets/Tests/Editor/Fixtures/physics-golden.json`
- Create: `packages/shared/src/exportUnity.test.ts`
- Modify: root `package.json`. Add the script `"gen:unity-world": "tsx packages/shared/scripts/exportUnity.ts"`.

**Interfaces:**
- Produces `kahve.json`: `{ half: number, objects: KahveObject[], spawn: {x,z}, tables: {x,z}[], tavla: {x,z}[], shops: {x,z,kind}[], spots: {x,z,yaw}[], cayci: {x,z}, seaZ: number }`. The objects are copied verbatim from `KAHVE_OBJECTS`.
- Produces `physics-golden.json`: `{ cases: { name, start: Body, inputs: MoveInput[], after: Body[] }[] }`.
  - Six cases from `KAHVE_WORLD`, 60 steps each: walk into the hall wall; walk around a table; sprint until tired; jump onto the sahil ledge; step down from the terrace; slide along a car diagonally.
  - `after[i]` is the body after step i.

- [ ] **Step 1:** Write the test `exportUnity.test.ts`. `buildWorldJson().objects.length === KAHVE_OBJECTS.length`. `buildGolden()` gives 6 cases with 60 steps each, and replaying case 0 with `stepBody` equals its `after`.
- [ ] **Step 2:** Run `pnpm vitest run packages/shared/src/exportUnity.test.ts`. Expected: FAIL (module missing).
- [ ] **Step 3:** Implement `buildWorldJson()` and `buildGolden()` (exported, pure) plus the script's `main` that writes the two files.
- [ ] **Step 4:** Run the test again (Expected: PASS). Then run `pnpm gen:unity-world`. Expected: both files exist, and kahve.json has more than 100 objects.
- [ ] **Step 5:** Commit: "Unity: export kahve world and physics golden traces".

### Task 2: C# physics port

**Files:**
- Create: `apps/unity/Assets/Scripts/World/Physics.cs`
- Create: `apps/unity/Assets/Tests/Editor/PhysicsTests.cs`

**Interfaces:**
- Consumes: `physics-golden.json` from Task 1.
- Produces (namespace `Sokak.World`):
  - `class Body { double x,y,z,vy; bool onGround; double stamina; bool tired; Body Clone(); static Body Create(double x, double z, double y = 0); }`
  - `struct MoveInput { double mx, mz; bool jump, crouch, sprint; }`
  - `struct Aabb { double minX,maxX,minY,maxY,minZ,maxZ; bool solid, opaque; }`
  - `class CollisionWorld { CollisionWorld(IReadOnlyList<Aabb> colliders, double half); }`
  - `static class Physics { const double SimDt = 0.05; static void StepBody(Body b, MoveInput i, double dt, CollisionWorld w); static double GroundHeight(double x, double z, double maxTop, CollisionWorld w); }`

- [ ] **Step 1:** Write `PhysicsTests.GoldenTracesMatch`. It loads the world from `kahve.json`, replays every golden case, and asserts each `after` field within 1e-6 and the booleans exactly. Add `PhysicsTests.StaysInsideBounds` (walk +x for 400 steps, then `x <= half - 0.35`).
- [ ] **Step 2:** Run `run-tests.ps1 -Platform EditMode`. Expected: compile FAIL (types missing).
- [ ] **Step 3:** Port `stepBody`, `groundHeight` and the grid line by line. Keep the iteration order of `near` as in TS: TS iterates a `Set` in insertion order, by grid cell (gx outer, gz inner) and collider order; use a `List` with a `HashSet` guard. Also port `KahveObject → Aabb` (`minY = y`, `maxY = y + h`, ± w/2, ± d/2).
- [ ] **Step 4:** Run EditMode. Expected: PASS, all golden cases.
- [ ] **Step 5:** Commit: "Unity: port shared physics, golden traces pass".

### Task 3: Blockout scene from the world JSON

**Files:**
- Create: `apps/unity/Assets/Scripts/World/WorldData.cs` (JSON model + `static WorldData Load()` from `Resources/World/kahve`).
- Create: `apps/unity/Assets/Scripts/World/WorldBuilder.cs` (MonoBehaviour: builds the ground, sea plane and one box per object; the material per kind comes from a small palette, warm evening colours).
- Create: `apps/unity/Assets/Editor/ProjectSetup.cs` (modify: add the `Assets/Scenes/Kahve.unity` scene with WorldBuilder, the directional light and the camera; build scenes = Boot, Kahve).
- Test: `apps/unity/Assets/Tests/Editor/WorldTests.cs`. Update `ProjectSettingsTests.BootIsTheOnlyScene` to `ScenesAreBootThenKahve`.

**Interfaces:**
- Produces: `WorldData { double half; KahveObjectData[] objects; Vec2 spawn; ... }` and `WorldData.ToColliders(): Aabb[]`, plus `WorldBuilder.Build(WorldData)`, which returns the root GameObject.
- Glass is drawn transparent; `solid: false` objects get no collision.
- Unity colliders are not used for walking (the physics port is). The boxes only carry `MeshRenderer`s, and are static-batched.

- [ ] **Step 1:** Tests:
  - `WorldTests.LoadsAllObjects`: count equals the JSON.
  - `WorldTests.BuildCreatesOneRendererPerObject`.
  - `WorldTests.SpawnIsWalkable`: `GroundHeight(spawn) == 0`, and spawn is not inside a solid collider.
  - `ProjectSettingsTests.ScenesAreBootThenKahve`.
- [ ] **Step 2:** EditMode. Expected: FAIL.
- [ ] **Step 3:** Implement. Run `ProjectSetup.Apply` in batchmode.
- [ ] **Step 4:** EditMode. Expected: PASS.
- [ ] **Step 5:** Take a batchmode screenshot of the Kahve scene from above and from the spawn (`Sokak.Editor.Shots.Capture` writes `Logs/shots/*.png`). Look at both; the hall, street and sahil must be recognisable.
- [ ] **Step 6:** Commit: "Unity: kahve blockout built from exported world".

### Task 4: Local prediction and network messages

**Files:**
- Create: `apps/unity/Assets/Scripts/Net/Messages.cs`:
  - `SnapshotParser.Parse(IDictionary<string, object>) → Snapshot { double t; int ack; double[] me; RemoteSnap[] players }`
  - `RemoteSnap { string id; double x, y, z, yaw; int flags }`
  - `InputMsg.ToDict(seq, input, yaw)`
- Create: `apps/unity/Assets/Scripts/World/Predictor.cs` (pure C#): `Predictor(CollisionWorld w, Body start)`, `IEnumerable<(int seq, MoveInput input)> Advance(double dt, MoveInput input)` (returns the steps to send, max 10 per call), `void Reconcile(int ack, double[] me)`, `void Teleport(double x, double y, double z)`, `Body Body`, `int Corrections`.
- Create: `apps/unity/Assets/Scripts/World/KahveSession.cs`. A MonoBehaviour that:
  - owns the room;
  - subscribes `room.OnMessage<IDictionary<string, object>>("s")` and `("tp")`;
  - drives the Predictor at `SimDt`;
  - sends `'i'`;
  - smooths the local view toward `Predictor.Body`, faster than one step.
- Tests: `apps/unity/Assets/Tests/Editor/PredictorTests.cs` and `MessagesTests.cs`.

**Interfaces:**
- Consumes: Task 2 physics, M1 `KahveConnection` / `BootScreen` (Boot loads the Kahve scene once joined and hands the room over through `KahveSession.Room`, a static).

- [ ] **Step 1:** Tests:
  - `MessagesTests.ParsesSnapshot`: a dictionary shaped like the msgpack decode, with `p` as `List<object>` of `List<object>` and numbers as long/double mixed.
  - `MessagesTests.InputDictHasProtocolKeys`: s, mx, mz, j, c, y, r, with ints 0|1.
  - `PredictorTests.ReconcileReplaysPending`: send 5 steps; the server acks 2 with a body moved +0.1 x; the result equals the server body plus steps 3–5 replayed.
  - `PredictorTests.LongFrameCapsSteps`: `Advance(3.0)` returns 10.
  - `PredictorTests.TeleportClearsPending`.
- [ ] **Step 2:** EditMode. Expected: FAIL.
- [ ] **Step 3:** Implement. Then check the yaw and axis convention against `apps/client/src/game/Game.ts`, where the input is built from the camera yaw. Write the rule as a comment in `KahveSession`.
- [ ] **Step 4:** EditMode. Expected: PASS.
- [ ] **Step 5:** PlayMode test `WalkTests.ServerMovesMeForward` (SokakOkey running). Join, hold input mz = −1 for 1 s, and assert the server's `me.z` decreased by 2.5–3.6 m. Add `WalkTests.OtherClientSeesMe`: a second Colyseus client in the same room sees my id in `p` with a moved position. Expected: PASS.
- [ ] **Step 6:** Commit: "Unity: predicted walking with server reconciliation".

### Task 5: Other players

**Files:**
- Create: `apps/unity/Assets/Scripts/World/RemotePlayers.cs`. Pure buffer: `Push(double serverT, RemoteSnap[])`, `Sample(double renderT) → IReadOnlyDictionary<string, RemotePose>`, with interpolation delay 100 ms and yaw interpolation on the shortest arc.
- Create: `apps/unity/Assets/Scripts/World/PlayerView.cs`. Capsule + world-space name plate (legacy `TextMesh` or uGUI world canvas, Turkish characters checked), tinted by `KPlayer.color`; "🤖" prefix for bots.
- Test: `apps/unity/Assets/Tests/Editor/RemotePlayersTests.cs`.

- [ ] **Step 1:** Tests:
  - `InterpolatesBetweenSnapshots`: halfway between t=0 and t=50, x is the mean.
  - `YawTakesShortestArc`: from 3.0 to −3.0 passes through π, not 0.
  - `AboardPlayerIsHidden`: flags & 8, then pose `visible = false`.
  - `LeftPlayerIsRemoved`: absent from 2 consecutive snapshots, then gone.
  - `SeatedFlagKept`.
- [ ] **Step 2:** EditMode. Expected: FAIL.
- [ ] **Step 3:** Implement. KahveSession creates and destroys `PlayerView`s from `Sample`.
- [ ] **Step 4:** EditMode. Expected: PASS.
- [ ] **Step 5:** Commit: "Unity: interpolated remote players with name plates".

### Task 6: Input, camera and HUD

**Files:**
- Modify: `apps/unity/Packages/manifest.json`. Add `com.unity.inputsystem` and `com.unity.cinemachine` (3.x), at the versions the 6000.3 registry resolves; pin them. Set Active Input Handling to "Input System Package" in `ProjectSetup`.
- Create: `apps/unity/Assets/Input/Sokak.inputactions`. Map `Walk`: Move (WASD + left stick + on-screen stick), Look (mouse right-drag + touch drag outside the stick), Sprint (Shift + a HUD button).
- Create: `apps/unity/Assets/Scripts/UI/Hud.cs`. On-screen joystick (`OnScreenStick`) bottom-left inside `Screen.safeArea`; the sprint button bottom-right; "N kişi kahvede" top-left.
- Create: `apps/unity/Assets/Scripts/World/FollowCamera.cs`. A Cinemachine `CinemachineCamera` with `CinemachineOrbitalFollow` + `CinemachineRotationComposer` on the local view. Look input turns the orbit. Movement is camera-relative: camera yaw → world mx/mz.
- Test: `apps/unity/Assets/Tests/Editor/HudTests.cs` (`JoystickInsideSafeArea` with a faked safe area; `CameraRelativeMove`: camera yaw 90°, stick up → world +x).

- [ ] **Step 1:** Write the tests. Step 2: EditMode → FAIL. Step 3: implement. Step 4: EditMode → PASS.
- [ ] **Step 5:** Run everything: EditMode and PlayMode (SokakOkey up). Take screenshots from the spawn with a second (headless) player standing nearby: the capsule and the name plate are visible.
- [ ] **Step 6:** Commit: "Unity: joystick, follow camera and HUD".

### Task 7: Checkpoint
- [ ] Run iOS export once (`publish-ios-export.ps1` is not needed; `BuildScript.ExportIOS` in batchmode is enough) to prove it still builds for iOS with the new packages. Expected: "Build Finished, Result: Success".
- [ ] Docs:
  - `Docs/Decisions.md`: the world exported from TS; the physics port + golden traces; capsules until M6; aboard players hidden until M4.
  - `Docs/SessionLog.md`
  - `Docs/Roadmap.md`: U2 done, TestFlight with U3.
- [ ] Run `heavy-mode.ps1 -Mode off`, then commit and push (branch + main). No TestFlight run.
