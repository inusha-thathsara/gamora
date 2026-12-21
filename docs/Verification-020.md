# v0.2.0 Windows candidate | Verification record

**Internal playtest only.** The regular keyboard and mouse route is outstanding. Windows desktop automation failed to initialize with CreateProcessWithLogonW error 3. No claim of unassisted completion or commercial clearance.

- Baseline tag v0.1.0-competition on 55fe253. Branch codex/stabilize-020. Retail 9eb8da4 and QA 680fe88 have identical tracked GamoraProject files. QA adds the driver and a separate product profile to the staged copy.
- Unity 6000.6.8f1 x64. Final builds reused the imported staging project after updating TowerProps. The first cold QA compile was stopped when its prop inputs became outdated. The final builds used the cached import. Repeat a full clean export before distribution.
- Evidence under Builds/Stabilize020 in the original workspace. retail2 contains the player, build.log and 204-file hash manifest including debug backups. qa2 contains the isolated build, hashes and story.log. Keep the QA player private.
- The old Tower Site death was consistent with the kill plane below Y = -7 after moving 7.2 m sideways. The original input was not recorded. A 15-second stationary test passed. Benchmark input is suppressed and death or scene replacement aborts measurement. Normal lateral traversal still needs live testing.
- The first fresh asset run found an additional randomized JunctionBox collider failure. The final build enables runtime mesh reads on all nine tower props. The final QA log had no CollisionMeshData errors, stripped shader warnings or exceptions. Unity still warns about future pre-baking requirements on 1,038 meshes. Review before upgrading engines. Verify shader size and CPU mesh memory impact during profiling.
- The scripted driver supplies items, accelerates sequences, uses direct interactions, suppresses hunts during timer tests and heals the test player. The benchmark state assertion checks inactivity. Compiled-player inspection independently checks omitted triggers. See Stabilization.md for the remaining route and AssetRegister.csv for unresolved rights.

## Retail checks

~~~
PASS Retail excludes f9Key
PASS Retail excludes f8Key
PASS Retail excludes run_benchmark
PASS Tower prop inventory
PASS CableReel.fbx.meta runtime collider input
PASS FallenTruss.fbx.meta runtime collider input
PASS Floodlight.fbx.meta runtime collider input
PASS FuelDrum.fbx.meta runtime collider input
PASS FuelDrumOlive.fbx.meta runtime collider input
PASS JunctionBox.fbx.meta runtime collider input
PASS SandbagWall.fbx.meta runtime collider input
PASS SatDish.fbx.meta runtime collider input
PASS WarningSign.fbx.meta runtime collider input
PASS Post-process resources retained
PASS QA driver outside retail project
PASS Retail assembly contains story and excludes QA
PASS No F9 item grant
PASS No benchmark trigger
~~~

## Assisted QA events

~~~
QA menu True
QA Beach player True
QA benchmark blocked during play True
QA radio and torch True
QA Jungle player True
QA radio carried True
QA cave solved True
QA ArmyCamp player True
QA first camp True
QA TowerSite player True
QA tower idle stable True
QA refuel separate True
QA transmission True
QA ArmyCamp player True
QA return True
QA two batteries True
QA one night battery True
QA low on arrival True
QA empty battery disables torch True
QA recharge True
QA torch drains True
QA third flare only saved True
QA Continue night True
QA flare identity restored True
QA torch charge restored True
QA battery not duplicated True
QA flares True
QA immediate save has 60 seconds True
QA Continue night True
QA rescue countdown fully restored True
QA seconds left 4.484571
QA save in final seconds True
QA Continue night True
QA exact remaining time restored True
QA landed
QA ESCAPED
QA credits to menu and save cleared True
QA STORY COMPLETE
~~~
