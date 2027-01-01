# SpaceMercsVibed
A mostly vibecoded MonoGame rendition of my SpaceMercs game concept. Unstable!

Become a mercenary commander in the dangerous Silver Strand, doing missions to pay the bills and improving your low-budget mothership into a respectable military force!

The best description of this game is that it is a blend of gameplay elements from space roguelikes (FTL, Void War, etc) and turn based tactics games (XCOM, Battletech, etc), set in an originl setting of my design. Code was developed through heavy use of Grok Build, though the data model is mine, the stats are my decisions, and game data files (including event text and other flavor text) are written by me directly.

As a Mono project, you should be able to check this out in Visual Studio Code and simply press F5. If you would rather just try this out without VS Code, just extract dist/SilverStrandRogues somewhere and run the executable.

## Menus

The window title, the main menu, and the in-game menu read Silver Strand Rogues. The main menu offers New Game, Load Game, the Datasphere, Settings, and Quit. Load Game stays unavailable until a save exists. During a run, M or Escape opens Resume, Save and Quit, Load Game, the Datasphere, Settings, and Quit to Main Menu. Settings is a placeholder. A drifting starfield sits behind the main menu, New Game, and the Load Game and Datasphere screens when those are opened from the main menu.

## The company

A new game chooses a difficulty, a commander name, a mothership name and hull, and a faction: Freelancer, Cardonan, or Brigand. Easy starts with 20,000 credits, Normal with 10,000, and Hard with 5,000. The company begins with generated ships and pilots and a small stock of spare weapons.

The overview shows the date and the credit balance. Day 1 is March 1, 2949, and later days follow the calendar. A smaller line under the date counts the days until the next bill. The balance is drawn in orange when it is negative. Advance Day moves the calendar. New contracts are posted on day 1 and every ten days, while fewer than eight are already up, and a posting drops off after its listed duration. On the first of each month the office locks until the monthly bill is paid. If the accounts cannot cover that bill, payment ends the company.

From the overview the rooms are Office, Ready Room, Bridge, Hangar, Missions, Operations, Fabricator, and Engineering. Fabricator and Engineering are placeholders.

## Office

Financial Report lists credits, pilot salaries, ship upkeep, and mothership upkeep, and it is where the monthly bill is paid. Customization renames the commander and the mothership. Spending and Faction Standing are sample panels.

## Bridge

An event can come up when the day advances. The Event station plays it as a short choice. The result and its consequences stay on screen until Continue, which can lead into a follow-up. Consequences can change credits, morale, gear, pilots, or ships. Communications lists messages. Opening a channel is still a placeholder. Navigation reports that its systems are online and has no travel screen yet. Trade is offline.

## Hangar

Each ship can be inspected, repaired, refitted, or scrapped. Ships with four or more components use a schematic of armor, structure, weapons, and modules. Repair and refit take days and credits and finish as those days pass. Refit edits a working copy until Start Work is accepted. Spare weapons are grouped by size, and identical weapons and modules stack in the list. Scrap pays out the hull and returns intact weapons and modules to stores. A ship already in the shop, or one deployed on a mission, cannot start another job.

## Missions

The mission board lists open contracts. Beside each contract's difficulty it shows an estimate of the fights aboard, such as "1-3 Combats" or "2 combats" when the estimate lands on the real count. Accepting one deploys up to six flight-capable ships, each with a pilot. Operations then walks that contract as a deck of cards. A choice can change the company or start a fight. A card that advances the day does so after its result is dismissed. Finishing the deck pays the contract and grants rewards already earned: credits, weapons, modules, pilots, and ships. A lost fight pays no contract fee and charges a failure fee of 10% of the base pay. Card rewards are still collected.

Standard Patrol draws a mixed deck. Intercept Hostiles runs about half as long, can include ordinary fights, and always ends on a single intercept. Guard Asset uses repel fights instead.

## Combat

Fights are real-time and can be paused with Space. A meeting starts with the squadron on the left and the hostiles in the far corner. A defense puts the squadron in a circle at the center and the hostiles around the edge. An intercept puts each side in a small group near an edge of the screen. Left-click selects a ship, a drag selects the player squadron, right-click moves, and right-click on a hostile orders an intercept. Losing window focus pauses the fight. Armor is lost before structure. Critical hits damage weapons and modules. Losing an essential system disables the ship or forces a withdrawal. Disabled enemy hulls can be bought as salvage from the battle results. Hovering a wreck shows a compact schematic. The same starfield sits behind the fight and holds still while the fight is paused.

## Pilots

The Ready Room lists the roster and sets the behavior each pilot starts the next fight with. Pilots earn experience from combat and from cards already played on a mission. Experience unlocks Cautious, Deepstrike, Support, and Chaser, in addition to Rookie. During a fight, B cycles the live behavior of the selected player ship. Named hero pilots can be hired once through events. Some captured enemy pilots join the company when the mission reward is collected.

## Saves and the Datasphere

Save and Quit writes a .SAV file under the user profile Saved Games\SpaceMercs folder. A fight in progress cannot be saved. Load Game reads those files from the main menu, or from the in-game menu after a warning that the current run will be replaced. The Datasphere is a discovery log of ships, modules, and weapons the company has obtained or salvaged, opened from either menu.
