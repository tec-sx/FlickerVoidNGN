# The kits

The level above the Framework extensions (`Docs/Extensions.md`): ready set-ups for one kind of game, each a `GameModule` a game lists, its data kinds, scene kinds, conditions, effects and systems. A kit here is the pristine copy: a game copies it into its own source and changes it there. Copying is not built yet; for now a game references the kit's project, as the courtyard does.

## Kits

| Kit | Namespace | Holds | Built |
| --- | --- | --- | --- |
| Interaction | `Straylight.Kits.Interaction` | `InteractionKit`, `Interactions`, `InteractionSystem`, `InteractableDefinition`, `InteractorDefinition`, `InteractionOffer`, `GestureType`, `FocusModeType`, `OfferView`, `InteractionEvent`, `InteractionEventType`, `InteractionEndType`; the data `interactable` and `interactor`; the scene kinds `interactable`, `interactor`, `lock` and `toggle`; the conditions `locked` and `toggledOn`; the effects `lock`, `unlock` and `toggle` | yes |
| Inventory | `Straylight.Kits.Inventory` | `InventoryKit`, `Inventories`, `Inventory`, `ItemStack`, `ItemDefinition`, `ItemReference`, `InventoryCondition`, `InventoryEffect`, `InventoryRuleType`, `InventoryEvent`, `InventoryEventType`, `InventorySystem`; the data `item`; the scene kinds `inventory` and `pickup`; the conditions `carries`, `carriesTagged`, `hasMoney` and `wearing`; the effects `giveItem`, `takeItem`, `giveMoney`, `takeMoney`, `takeAll` and `pickUp` | yes |
| Interface | `Straylight.Kits.Interface` | `InterfaceKit`, `InterfaceSystem`, `InterfaceTexts`, `Model`; `Menus` (`MenuShell`, `KeyHint`, `AnswerTexts`), `Title` (`FlowContent`, `TitleAction`, `FlowLabels`), `Hud` (`HudShell`, `HudPartType`); the views, theme, fonts and pictures under `Views` | yes |
| Dialogue | `Straylight.Kits.Dialogue` | `DialogueKit`, `Conversations`, `DialogueSystem`, `SpeakerDefinition`, `DialogueKind`, `Participant`, `LineNode`, `ChoiceNode`, `ChoiceOption`, `ChoiceView`, `TalkEffect`, `InConversationCondition`, `DialogueEvent`, `DialogueEventType` | yes |
| Map | `Straylight.Kits.Map` | `MapKit`, `Maps`, `MapSystem`, `MapSection`, `MapDefinition`, `MapLayer`, `MarkerDefinition`, `MapMarker`, `MapMarkerView`, `CompassMark`, `MapEvent`, `MapEventType`, `MapEffect`, `MapRuleType`, `DiscoveredCondition`; the data `map` and `marker`; the scene kinds `mapMarker` and `mapNavigator`; the condition `discovered`; the effects `discoverMarker`, `trackMarker` and `clearWaypoint` | yes |
| Story | `Straylight.Kits.Story` | `StoryKit`, `Quests`, `StorySystem`, `StoryEventsSystem`, `QuestDefinition`, `QuestObjective`, `QuestStateType`, `QuestIsCondition`, `QuestEffect`, `QuestRuleType`, `QuestEvent`, `QuestEventType` | yes |

## Rules

- **One level above the extensions.** A kit references the Framework's projects, the extensions it builds on and other kits; nothing below references a kit.
- **The Framework's discipline, a little looser.** The same build rules and tables, with one exception: kits read their data with source-generated JSON, whose code calls `GetType`, so their banned symbols (`Source/Kits/BannedSymbols.txt`) are the Engine's but that one.
- **Data first.** What a designer changes is data: definitions (`.sldata`, read from `GameOptions.DataFolder`), scene rows, and the Framework's conditions and effects inside them.

## Layout

- `Source/Kits/<Name>/Straylight.Kits.<Name>.csproj`, tests under `Tests/Kits/<Name>`.

## Interaction

Ported from the old engine's interaction system, itself the Unreal FVInteractionSystem.

- **Interactors** (`"interactor": { "definition": "Interactor.Person", "focus": "pointer", "player": true }`) find their focus each frame: what the pointer is over (an interactable or a part under one), the nearest interactable in front within the definition's `range` and `angle` (`nearest`, the default), or what a script names (`SetFocus`). An `occluded` interactable is not found through a static body between the interactor's eyes and its point. A player's interactor reads the game's actions; any interactor is driven by `Press`, `Release`, `Request` and `Cancel`. Playing, its entity carries the definition's `grantedTags`.
- **Interactables** (`"interactable": { "definition": "Interactable.Bell", "enabled": true }`) offer up to four things (`InteractionOffer`): an input (the kit's default, `Input.Use`, when none), an action under `Interaction.Action`, a gesture (`press`, `hold` and `mash` for `seconds`, `presses`; `hover`, done by resting the focus on it for its seconds; `automatic`, done once in reach), a display text, conditions (asked with the interactor as instigator; a failing one's `failureText` is what the offer says it needs, or `hideWhenFailed`), effects, a weight (the heavier of two on one input is done) and its uses (-1 for no end). The definition adds a cooldown after each use, the interactor kinds it `accepts` (none: any), its `reach` (0: the interactor's) and the height it is looked at by. An interactor's `blockedActions` keep it from a branch of actions.
- **Reach and approach**: an offer asked for out of reach waits (`Approach` event) and begins once the interactor comes within reach, so a point-and-click game walks there and the kit does the rest; an interaction under way ends out of reach a quarter metre past it.
- **What a prompt shows**: `GetOffers(interactor)` gives each offer of the focus (`OfferView`: input, action, text, gesture, can it be done, in reach, what it needs, how far along).
- **Events** (`game.Events.Get<InteractionEvent>()`): focused, unfocused, approach, started, succeeded and ended, with how it ended (`InteractionEndType`).
- **Locks and toggles**: `"lock": { "locked": true, "needs": { ... } }` with the condition `locked` and the effects `lock` and `unlock`; `"toggle": { "on": false, "onEffects": [ ... ], "offEffects": [ ... ] }` with the condition `toggledOn` and the effect `toggle` (`to` true or false, else the other side). Each names its thing by `entity` (an id), else the target, or `"on": "instigator"`. Saves keep locks, toggles and each interactable's uses, cooldown and whether it is on.

## Inventory

Ported from the old engine's inventory, without its grid footprints, charges and loot tables (left for the discussion).

- **Items** (`"type": "item"`): a category tag, kilograms of one, how many a stack holds (`maxStack`, 0 for no end), what it is worth, `questItem`, what using one does (`useEffects`, with the owner as instigator and target) and whether it is used up (`consumed`), and the slot it is worn in (`slot`).
- **Inventories** (`"inventory": { "capacity": 20, "maxWeight": 0, "money": 5, "items": [ { "item": "Item.Ale", "count": 2 } ], "worn": [ "Item.Coat" ] }`) on the protagonist, a chest, a shopkeeper: an `Inventory` object each (they are few), its stacks in the order they came, limits in stacks and kilograms (0 for none), its money and what it wears, a slot to an item. `Inventories` gives, takes, moves (one item, or everything with the money: `MoveAll`), changes money (never below none), uses, equips (taking off what the slot held) and picks up (`"pickup": { "item": "Item.Ale", "count": 1 }` lying in the world; taken whole, its entity is destroyed, which the scene's save keeps).
- **Rules**, about the instigator unless `"on": "target"`: `carries` (`item`, `count`), `carriesTagged` (`category`, `count`), `hasMoney` (`amount`), `wearing` (`item`); `giveItem`, `takeItem`, `giveMoney`, `takeMoney`, `takeAll` (the target's everything to the instigator) and `pickUp`. Items are named by id and found when first asked, as rules inside data are read before all the data is.
- **Events** (`InventoryEvent`): added, removed, money changed, used, equipped, unequipped and picked up, cleared first in the frame. Saves keep each inventory's items, money and what it wears, and what is left of a pickup taken in part.

## Map

Ported from the old engine's maps: maps and their layers, points of interest, discovery, the waypoint and the compass. The pictures and their views are the Interface kit's.

- **Maps** (`"type": "map"`): `layers`, each a picture and the ground it covers (`bounds`: west, north, east and south as world X and Z, the picture's top north, -Z), perhaps only between two heights (a floor); `availableWhen` (once the player owns it) and `priority` (an interior's map over the town's). `Maps.Map` and `Layer` are the ones under the navigator (`"mapNavigator": { }`, the protagonist), told as `MapChanged`.
- **Markers** (`"type": "marker"`; `"mapMarker": { "definition": "Marker.Inn", "label": { ... }, "discoveredFact": "Found.Inn", "enabled": true }`): an icon, a priority, `visibleWhen` (asked with the navigator as instigator), whether it shows on the map and on the compass (within `compassRange`), and whether it must be found first (`discover`, by coming within `discoverRadius`, or the effect `discoverMarker`), which sets its fact.
- **What views read**: `GetMapMarkers` (each shown marker's place on the layer's picture, name, icon, priority, whether tracked) and `GetCompass(marks, facing)` (each marker's bearing from the way faced, clockwise from north, and its distance; the waypoint always). The waypoint is a marker (`Track`, `trackMarker`) or a point (`SetWaypoint`, a pin); `clearWaypoint`.
- **Events** (`MapEvent`): discovered, shown, hidden, waypoint changed, map changed. Saves keep the markers' state with their scenes and the waypoint in the `map` section.


## Dialogue

Ported from the old engine's conversations: one conversation at a time, its graph a flow file made of lines and choices.

- **Speakers** are data with their own extension: a `.slspeaker` file (no `"type"`) gives an id, a name and a portrait.
- **Participants**: the scene kind `"dialogue": { "speaker": "Speaker.Keeper", "conversation": "Flows/Keeper.slflow" }`; one with no conversation only speaks in others'.
- **Flow nodes**: `line` (`speaker`, a reference by id, else the owner; `text`; `seconds`, 0 to wait for the player, as the game is the player's pace) and `choice` (up to three `options`, each `text`, `conditions`, `effects` and `hideLocked`; outputs `first`, `second`, `third`). A locked option shows its failed condition's `failureText`; with none to take the conversation ends.
- **`Conversations`**: `Start(instigator, owner)` (the effect `talk`, as a Talk offer does), the line shown (`Speaker`, `Text`, `LineWaits`), `Choices`, `Advance`, `Choose(index)`, `End`; the condition `inConversation` (`withTarget`). It ends as its graph finishes or its owner is gone; a line from another flow shows the same way.
- **Input**: while a conversation goes on the kit holds `Input.Context.Dialogue`: `Input.Accept` goes on, `Input.Choice.1` to `3` take an option, `Input.Back` leaves.
- Not ported: barks, the speaker's mood and animation, the save block during a conversation (a save in one loses its place).

## Story

Ported from the old engine's quests.

- **Quests** are data with their own extension: a `.slquest` file gives `startWhen` (empty: only an effect starts it), `objectives` (each an `id`, `text`, `doneWhen`, `shownWhen`, `optional`), `failWhen`, `onStarted`, `onCompleted`, `onFailed`; `Needed` is worked out as it loads.
- **State in facts**: a quest's id holds its `QuestStateType`, an objective's id is true once done, `Story.Tracked` names the tracked quest; saves keep them with the facts.
- **`Quests`**: `GetState`, `IsDone`, `IsShown`, `Start`, `Complete`, `Fail`, `CompleteObjective`, `Track`, `Tracked` (a started quest is tracked when none is; an ended one passes it to one still going on), `Player` (whom conditions are checked for). `StorySystem` evaluates them at the start and as facts change, again while their effects change facts (8 passes at most); `StoryEventsSystem` clears the quest events first in the frame, so a reader later in the frame sees every change of it.
- **Rules**: the condition `questIs` (`quest`, `state`); the effects `startQuest`, `completeQuest`, `failQuest`, `trackQuest` (`quest`) and `completeObjective` (`objective`).
- Not ported: a quest's own flow graph, knowledge entries (facts cover them).

## Interface

The shell a game pushes its pages into, from the old Bleeders interface (its Noesis XAML copied, its bindings rewritten to the Framework's `Menu`, `MenuNode`, `MenuContent` and `NoteQueue`): the look, the HUD's frame, the hub's navigation and the title. It knows no gameplay kit; the pages and HUD parts are the game's code.

- **Views** ship inside the assembly under their path below `Views` (`Hud/HudView.xaml`, `/Images/MapGrid.png`); a Debug build reads them from the folder so a saved XAML remakes its view. The theme (`Themes/GameTheme.xaml`) is set as the game starts.
- **The game's templates**: `AddTemplates(path)` merges a resource dictionary of the game's over the theme (the Framework's `ViewLibrary.AddResources`), holding a `DataTemplate` for each view model the game pushes in, so every view finds it.
- **HUD** (`HudShell`, on the layer at `LayerStack.HudOrder`, hidden under a menu): four places (`HudPartType` `Top`, a strip along the top; `TopLeft`, a panel at the top left; `TopRight`, a panel at the top right; `Bottom`, the action bar) that `SetHudPart(part, model)` fills with a view model of the game's, the Framework's notes under the top right panel (each with its word at the right, such as TAKEN), and the key to the hub at the bar's right. An empty place is not drawn.
- **Hub** (`MenuShell` over a Framework `Menu`, holding `Input.Context.Menu` and pausing as `Pause.Menu`): the kit's GAME page (Resume, Quit with a question; the card of the hour and the time played, and the place and the waypoint the game tells with `GameFlow.SetNow`), then up to two pages of the game's added by `AddHubPage(title, content)`, or `AddHubPage(title, sections)` for a page of tabbed sections, before the hub first opens (it is made then: three pages at most, as the Framework's `MenuNode` holds); `HasGamePage = false` leaves GAME out for a game with a pause menu of its own, and three pages of the game's fit. Pages and sections slide as they turn (the Framework's `PageSlider`). `Input.Hub` opens `HubKeyPage` (the first page unless set), `Input.Back` opens the first page the frame after (the menus read Back too), both only while the world's input context is the innermost (a conversation's keys are its own); `OpenHub`, `OpenHubAt(page)`. In a menu `Input.Section.1` to `.3` choose the page's section, hinted on the bottom bar when bound, and the bar's path names each level down to the one shown (CHARACTER / ABILITIES / PERKS).
- **Title and pause menu** (the old game's one main menu): `new InterfaceKit(true, version)` shows the title's menu at the start, which Back does not close: GAME (Continue, which loads the newest save and is off with none; New game, which closes it over the running game; Quit) and SAVES (LOAD; SAVE off). With `HasGamePage = false`, Back over the world opens the pause menu (`PauseMenu`, `OpenPauseMenu`): GAME (Resume; Main menu, which asks, then starts a new game in `TitleScene` under the title; Quit, which asks) and SAVES (LOAD and SAVE), and `GameFlow` is its GAME page. SAVES (`SavesContent`, `SaveCard`) shows three cards to a page: LOAD the saves there are, newest first, SAVE the slots `Save1` to `Save7`; saving over a save, deleting and loading in a game ask first, and a load closes the menu (`LoadSave`). The saves have no pictures yet, so a card shows an empty picture place.
- **Words** are `InterfaceTexts`, keys `Interface.*`.
- **The courtyard's pages** (`Samples/Courtyard/Interface`, `CourtyardHud`): the compass strip in `Top` (the four ways and the markers a quarter turn either side of where the navigator faces, the waypoint in the accent), the minimap and the waypoint in `TopRight`, the offers of what the player faces in `Bottom` (its kind, up to four offers with their key, why one can't be done, a hold's or mash's progress), and the ITEMS page (the player's stacks, weight and money, the chosen item's card with Use and Wear or Take off, opened by `Input.Hub`) and MAP page (the plan of the map in use, its layers as storeys, the markers and the player, dragged and zoomed; the chosen marker set or cleared as the waypoint; the quests with their objectives). While a conversation goes on the action bar shows it (`ConversationPanel`: the speaker, the line and the key that goes on, or the options with their keys and why one is locked), and the top right panel shows the tracked quest's next step. Their slots are fixed, so a frame makes no object. In the courtyard, Bram talks (`Flows/Bram.slflow`) and gives the quest `Quest.Bell` (`Data/Bell.slquest`). Tests in `Tests/Samples/Courtyard`.
- Not ported: settings and key-binding pages, the character, journal and abilities pages, conversation and scanning on the HUD, the map's legend of kinds.
