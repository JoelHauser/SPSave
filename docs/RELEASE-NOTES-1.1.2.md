**For SPT 4.1.6** (Escape from Tarkov 0.16.9.40743). Solo PMC raids.

### What's fixed
- **RECONNECT blocked by carry limits:** after a transit to another map, RECONNECT and LEAVE could refuse because you carried more of a limited item (such as keycards) than the menu allows, even though it's allowed in a raid. They now skip that limit for the saved raid. Thanks to L1monat54 for the report and the logs.
- **Map access keys:** a saved raid no longer asks again for the keycard you used to get in.
- **LEAVE buttons:** if the saved raid can't be started, the buttons come back instead of staying off.

### Updating from 1.1.1
1. **Close the game and the SPT server.**
2. **Extract `SPSave-1.1.2.zip` into your SPT folder** and let it overwrite both files:
   - `BepInEx/plugins/SPSave.dll`
   - `SPT_Runtime/user/mods/SPSave/SPSave.Server.dll`
3. **Start the server, then the game.**

A raid you saved with 1.1.1 can still be resumed after updating.

### New install
Extract `SPSave-1.1.2.zip` into your SPT folder and restart the server.
