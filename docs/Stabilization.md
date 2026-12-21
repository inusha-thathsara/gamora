# Last Signal 0.2.0 | Windows stabilization

The competition baseline is the local annotated tag v0.1.0-competition at 55fe253. Keep the original player available for comparison. This branch preserves the existing Windows product identity to avoid silently switching player profiles. Build directories must be new and outside the checkout.

## Build and regression gate

Use PowerShell 7 with Git, tar and the licensed Unity 6000.6.8f1 editor with Windows Mono support. Commit game and tool changes first. Use a disposable test account or profile for manual testing. Do not distribute the QA player.

~~~powershell
$unity = 'E:\Program Files\Unity\installs\6000.6.8f1\Editor\Unity.exe'
./Tools/Verify.ps1
./Tools/Build.ps1 -Unity $unity -Output E:\LSBuilds\qa020 -QA
./Tools/Build.ps1 -Unity $unity -Output E:\LSBuilds\release020
./Tools/Verify.ps1 -Player E:\LSBuilds\release020\Player
~~~

Each invocation exports tracked project files from HEAD. The optional -ShaderCache directory seeds only Unity shader data. Preserve revision.txt, hashes.csv, build.log and QA story.log. Compare build logs, inputs and results across runs. Unity may emit differing generated IDs and timestamps. The raw Player folder can include debugging backups. Exclude BackUpThisFolder_ButDontShipItWithYourGame and debug symbols from distribution.

The QA build injects Tools/FinaleTest.cs into an exported copy and uses a different product name. It accelerates story time, grants items, invokes interactions, suppresses hunts and heals the player during timer checks. It exits on failure. Verify.ps1 checks retail guards, all tower prop mesh import flags and postprocessing settings. With -Player it checks the built Mono assembly for diagnostic entry points and the QA driver.

## Unassisted acceptance route

Run the retail executable from a clean Windows profile. Do not enable test hooks or supply equipment. Record the build hash, hardware, resolution, input device, times, deaths, pauses and results. Save logs before each restart.

1. From Main Menu open Controls, return via Esc, check F11, then New Game. Confirm Shift+F8 does not launch a benchmark.
2. Search Beach crates, equip the radio and torch. Verify the walkie-talkie body, battery display where applicable, inventory actions and journal. Test pause, Controls and resume.
3. Traverse Jungle and cave. Collect food, notes, crystal shards and fuse. Solve the lock using the clues. Check torch use and enemy encounters.
4. Cross the bridge on the first camp visit. Confirm no rescue call. Search the supply shed and collect fuel and cable. Verify bridge recovery on a separate run.
5. At Tower Site stand still for 15 seconds after gaining control. Repeat after skipping the intro and switching focus. Record starting and ending coordinates if available. Check F9 does not refill equipment or vitals. Walk both edges of the approach. Inspect cable reel, floodlights, sandbags, drums and sign for collision and visibility.
6. Interrupt and resume refuelling, complete the hold, then connect the cable separately. Restore power, tune and transmit. Follow the trail back to camp without a redirect.
7. Verify the low torch charge, deplete the torch, collect and use a battery. Light one flare, quit, Continue and check charge, flare identity and remaining pickups. Light the others and survive the live holdout. Board the helicopter, watch credits and confirm Continue clears.
8. Repeat from a new game. Test solo death and retry, skipped intros and Continue from each chapter. Record regressions and attach player logs. Do not sign off based on the automated route.

## Rights review

AssetRegister.csv groups tracked non-meta files by source folder. A row identifies a review group, not proof of authorship or a license. Split mixed-source groups as receipts become available. Review Unity packages and their notices separately using GamoraProject/Packages/packages-lock.json. Track commercial distribution and editable-source sharing independently. Keep receipts outside public Git.
