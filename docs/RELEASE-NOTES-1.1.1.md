**For SPT 4.1.6** (Escape from Tarkov 0.16.9.40743). Solo PMC raids.

### What's fixed
- **Stuck on "Critical error" in the main menu:** with a saved raid waiting, the menu could get stuck on "Critical error: SPSave: this profile has a saved raid waiting", with RECONNECT and Exit not responding. It happened when the game tried to change your profile on its own, for example failing a timed quest that ran out while the raid was saved. You now get a short notice instead, and the change goes through after the raid. Thanks to leef_63401 for the report and the logs.
- **Saving after death:** SAVE & QUIT could still be pressed in the few seconds after you died or while extracting, which skipped the death or the extract. The button now goes away once the raid is ending.
- **Autosave interval:** changing "Autosave every (minutes)" in F12 during a raid now takes effect within 30 seconds, instead of after the old interval ran out.
- **BTR gunner:** the BTR gunner is no longer saved. The BTR doesn't come back after a resume, so the gunner used to come back on foot.

### Updating from 1.1.0
1. **Close the game and the SPT server.**
2. **Extract `SPSave-1.1.1.zip` into your SPT folder** and let it overwrite both files:
   - `BepInEx/plugins/SPSave.dll`
   - `SPT_Runtime/user/mods/SPSave/SPSave.Server.dll`
3. **Start the server, then the game.**

A raid you saved with 1.1.0 can still be resumed after updating.

### New install
Extract `SPSave-1.1.1.zip` into your SPT folder and restart the server.
