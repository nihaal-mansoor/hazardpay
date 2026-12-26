# Co-op (v0.4)

Up to 4 contractors. One player hosts; everyone else joins with the host's **crew code**. Connections go through Unity Relay (Unity Gaming Services, anonymous sign-in, no accounts), so nobody needs to open ports.

## Playing with a friend
1. Send your friend the game: `HazardPay/My project/Builds/HazardPay-coop.zip` (about 50 MB; the build folder without the debug files). They right-click it, **Extract All**, and run `HazardPay.exe` from the extracted folder (a Unity game can't run from the .exe alone: it needs `HazardPay_Data` and the DLLs next to it). Windows may say "Windows protected your PC" because the game isn't signed: **More info > Run anyway**. You both need the same build.
2. Host: start the game, choose **Host Co-op**. A 6-letter crew code appears; **Copy code** and send it.
3. Friend: start the game, choose **Join Co-op**, type the code, press Enter.
4. You both see the crew list. The host presses **Start Contract**.
- Pause menu (Esc) shows the crew code. The host's **End Co-op** ends the session; a crewmate's **Leave Crew** leaves it.
- Windows may ask to allow the game through the firewall the first time: allow it.
- Friends can join mid-contract; they appear aboard the ship.

## Testing alone
- **Two copies on one PC, no internet:** run `Builds/Windows/Co-op test on this PC.bat`. Window 1 hosts, window 2 joins. Start the contract from window 1.
- **Crew codes on one PC:** start the game normally and **Host Co-op**, then run `Second copy (online test).bat` and **Join Co-op** with the code (the second copy needs its own identity, which the .bat gives it).

## How it works (for development)
- The host runs the world: creature AI, spawning, the director, the clock, quota and scrip. Crewmates see copies and send requests (land, launch, sell, buy, summon, harvest, pick up) to the host.
- Your own player is fully local (movement, aim, inventory); `NetPlayer` mirrors it to the others as a contractor in a hazard suit with a name tag. Creatures on the host hunt the nearest contractor; bites, pins and thefts are sent to that player's machine.
- Loot is shared: the scrip and quota belong to the crew. More crew means more creatures and less loot per kill (1 player 100%, 2: 70%, 3: 55%, 4: 45%) and a higher quota.
- Code: `Net/` (`NetSession` connecting, `NetGame` shared state and requests, `NetPlayer`, `NetCreature`, `NetItem`, `NetCarryable` carried physics, `NetProp` the sled, `NetBuggy` the buggy, `CrewGear` crewmates' gear in the host's save), `Creatures/Creature.Net.cs` (the crewmate's copy of a creature), `WorldItem`/`Corpse` (host-owned items and carcasses).
- Putting a body in its place with E (table, buggy bed, chute): a crewmate lets go of it and sends `NetCarryable.PlaceRpc`; the host checks it is near and there is room (`PlayerCarry.ServerPlace`), else it stays where it fell.
- Bridge tests: `PlaytestCommands.CoopHostLocal`, `CoopJoinLocal`, `CoopHostOnline`, `CoopJoinOnline <code>`, `CoopStatus`, `CoopLeave`.
- Scripted two-copy tests (carrying, lifting together, cutting, selling, bolts, sled, the buggy: seats, a 200 m drive with three bodies in the bed, fuel and the pump, rams, bodies in the road, the tow hook; limb poses, deeds and store, region gates, hold, launch, crewmates' gear and Continue): play, `PlaytestCommands.CoopHostLocal`, start `Builds/Windows/HazardPay.exe -join-local -mute -coop-probe -screen-fullscreen 0 -crew-key probe-crew`, wait for `CoopStatus` crew=2, `PlaytestCommands.BeginAndLand`, then `CoopCommands.Online all` and `CoopCommands.Report`. `-coop-probe` makes the build obey the host's test commands (`Net/CoopProbe.cs`, `Net/CoopProbe.Buggy.cs`); without it a copy ignores them. Test copies (`-coop-probe`, `-autoland`, `-dev`) keep their own save, records, XP and journal (`Core/Profile.cs`), so a test never touches the player's. `-crew-key name` fixes the id the host saves a crewmate's gear under (otherwise a random id kept in PlayerPrefs). Editor-only checks: `CoopCommands.Offline all`. How physics objects are networked: BUILD-PLAN.md, S1 "In the game"; the buggy: S2 "In the game".

## Voice chat
Built on Netcode itself (no Vivox, no extra accounts). Only runs in co-op: single player never opens the microphone.
- **Talk:** hold **T** (push-to-talk, rebindable). With push-to-talk off in the settings, the mic opens when you speak louder than the activation level (it stays open 0.4 s after you stop); T still works.
- **In the room:** voices come from the crewmate's head, fade out linearly to silence at **25 m**, and sound muffled through walls.
- **Walkie-Talkie** (Requisitions, 60 scrip, 0.3 kg, goes on the hotbar or in the bag): while you carry one, holding T also goes out over the radio. Every crewmate carrying one hears you at any distance, flat (not 3D) with a radio sound (300-3400 Hz band-pass, light distortion, hiss) and a squelch click at the start and end. Open-mic speech doesn't go over the radio; only T does.
- **Dead crewmates** (spectating) are heard only by other dead crewmates, everywhere. They still hear the living near the camera they're watching through, like in Lethal Company (`NetVoice.DeadHearLiving` turns that off).
- **On screen:** bouncing bars over a talking crewmate's head; a list at the top left of crewmates talking on the radio or while down; your own TALKING / RADIO chip with a mic level meter beside the health bar (in open-mic mode it shows all the time, with the activation level marked).
- **Settings** (`Net/VoiceSettings.cs`, saved on this PC): on/off, push-to-talk or open mic, voice volume, mic boost, microphone, open-mic activation level.
- **Bandwidth:** 16 kHz mono in 20 ms frames, IMA ADPCM (4 bits a sample): 167-byte packets, 50 a second while talking, about **8.4 KB/s (67 kbit/s) per speaker**, plus packet headers (about 10 KB/s in total). Nothing is sent while you're quiet. The host receives each speaker once and forwards to each listener who could hear it (in range, on the radio, or dead), so the host's upload is at most about 3 x that per speaker in a crew of 4.
- **How it works:** `Net/VoiceHub.cs` (one per machine, creates itself) captures the mic, encodes (`Net/VoiceCodec.cs`) and sends frames to the host as unreliable named messages (`HP.Voice.Up`); the host relays them (`HP.Voice.Down`) with the speaker's id. Each frame has a sequence number (late ones are dropped, short gaps are filled with silence) and decodes on its own. On each listener, `Net/NetVoice.cs` (on every NetPlayer) feeds an 80 ms jitter buffer played by `Net/VoiceOutput.cs` (an AudioSource on the crewmate's head that plays a clip of ones; `OnAudioFilterRead` multiplies the voice in, so Unity's 3D panning and rolloff apply to it).
- **Testing on one PC:** both copies use the same microphone, so start one with voice chat turned off in the settings (or test with two PCs). Use headphones, or you'll hear yourself echo.

## Tested (2026-12-19)
Build as local host + editor as client: join, mirrored state and clock, the client starting the contract and landing through the host, 39 creature copies, hits and kicks from the client killing host creatures, carcass harvests and item pickups granted by the host, loot that doesn't fit dropping at your feet, selling at the chute (scrip on both sides), late join mid-day, crewmate avatars and name tags. Online hosting through Relay produced a crew code. Not yet tested: two people over the internet, the boss in co-op, deaths and launches with a crew.
