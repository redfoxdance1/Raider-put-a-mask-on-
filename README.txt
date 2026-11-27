Raider, put a mask on! | RimWorld 1.6

INSTALL
Extract the Triage folder into your RimWorld installation's Mods folder.
The resulting path should be Mods/Triage/About/About.xml.
Enable Raider, put a mask on! in the game's Mods menu and restart when prompted.
Requires the base game only. The compiled mod is included.

MANUAL FIELD ORDER (1.2.2)
Select one doctor, drafted or undrafted. Right-click a patient, open the Triage! menu,
and choose Treat with medicine or Treat without medicine. Give the order once
per doctor. Each doctor continues until no eligible bleeding wound is free.
You can order several doctors to help the same downed colonist or outsider.

Treat with medicine uses one dose per completed wound. The doctor checks
their inventory, then fetches permitted medicine from a reachable map stack.
If supplies run out, this order ends. Choose Treat without medicine to keep
working bare-handed. That choice never consumes a dose.

For an update, close RimWorld and replace the existing Mods/Triage folder
with the one in the ZIP. Restart and select one doctor to see the new menu.

AUTOMATIC CARE
Enable Doctor work for two or more colonists and leave them undrafted.
When a colonist in bed or downed in the field has several bleeding wounds,
available doctors can bandage different wounds on that patient at once.
Helpers use their medical tending speed and work without medicine. Each
finished bandage counts as a tend on that wound. It does not restore lost
blood or instantly heal the injury.

When a regular tending job is already underway, helpers leave the heaviest
bleed for the lead doctor. With only one bleeding wound left, a busy lead
doctor has it covered. A helper moves on if another doctor finishes the same
wound first. Colonists and colony prisoners assigned "No medical care" are excluded.

QUICK IN-GAME CHECK
With three undrafted doctors and a resting colonist who has three or more
untended bleeding wounds, prioritize tending with the first doctor. Leave the
other two available with Doctor work enabled. Watch their job reports for
"Triage!" and the patient's Health tab for individual wounds becoming tended.

SOURCE
The Source folder includes the C# and project file. To rebuild with the .NET
SDK, run dotnet build Source/Triage.csproj -c Release in this folder.
