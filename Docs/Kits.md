# The kits

The level above the Framework extensions (`Docs/Extensions.md`): ready set-ups for one kind of game, each a `GameModule` a game lists, its data kinds, scene kinds, conditions, effects and systems. A kit here is the pristine copy: a game copies it into its own source and changes it there. Copying is not built yet; for now a game references the kit's project, as the courtyard does.

## Kits

| Kit | Namespace | Holds | Built |
| --- | --- | --- | --- |
| Interaction | `Straylight.Kits.Interaction` | `InteractionKit`, `Interactions`, `InteractionSystem`, `InteractableDefinition`, `InteractorDefinition`, `InteractionOffer`, `GestureType`, `FocusModeType`, `OfferView`, `InteractionEvent`, `InteractionEventType`, `InteractionEndType`; the data `interactable` and `interactor`; the scene kinds `interactable`, `interactor`, `lock` and `toggle`; the conditions `locked` and `toggledOn`; the effects `lock`, `unlock` and `toggle` | yes |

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
