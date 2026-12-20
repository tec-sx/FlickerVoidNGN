# Editor UI rules

Rules for every new piece of editor interface (owner brief and approval, 2026-11-26): maximum working area, thin borders, frequent actions as small overlay buttons on the viewport, warm colours (no neutral grey), things in categories, never a long list to scroll. Godot is never a reference for the look. The design, mockups and palettes are in the design document "Editor redesign: plan and design"; read it before designing UI.

The picture comes first, hands stay on the picture, the look is warm and calm, categories replace lists, and each thing has one place.

## Space

- **R1. The picture comes first.** A feature never takes viewport area for good: it lives in the side column, in a dock that closes, or as an overlay button. The viewport keeps at least 79% of a 1920 x 1080 window in the default layout.
- **R2. Hairlines only.** Borders are 1 px in the Line colour. No frames, gaps between panels, shadows on docked panels or boxes inside boxes. Group with spacing: 2 px inside a group, 8 px between groups.
- **R3. Sizes come from the kit.** 22 px rows, 30, 26 and 24 px bars, 3, 4 and 6 px corners. A test fails on a size written into a view.
- **R4. Nothing is cut off.** At the default layout labels and numbers show in full; a long name is shortened in the middle and has a tooltip.

## Placement

- **R5. Frequency decides the place.** Many times a minute: an overlay button on the viewport with a shortcut. Many times an hour: the side column. Less often: the command palette or a menu.
- **R6. Everything opens in place.** A form is a tab in the context panel, a canvas is a document tab, anything with a timeline goes in the bottom dock, a creation opens in the creator with a breadcrumb. No new window; no modal dialog except to confirm losing work.
- **R7. Only what is relevant.** The context panel shows the tabs that belong to the selection, brought to the front.
- **R8. One place for each value.** A value is edited in one place; anywhere else links there.

## Organisation

- **R9. No long lists.** A flat list never passes 12 rows. Group into named sections, tabs or a rail, at most 7 groups.
- **R10. What can grow can be searched.** Assets, entities, components, settings and nodes each have a search box.
- **R11. Categories use the owner's words** (Sun, Sky, Fog, Grade), not the code's structure.
- **R12. Folded sections speak.** A closed section says what it holds in one line. Common values first; rare ones under More.

## Colour and type

- **R13. Colours come from the theme.** No colour is written into a view; a test fails on one.
- **R14. Warm and quiet.** Surfaces stay nearly colourless and warm. One accent marks selection, focus, unsaved work and the single primary action on screen.
- **R15. A colour means one thing.** Accent, green (running, done), yellow (warning, in progress), red (error, delete), blue (reference), X/Y/Z (axes only). A kind of asset may carry a tint beside an icon and a name; colour is never the only signal.
- **R16. Contrast.** 7:1 for primary text, 4.5:1 for all other text, 3:1 for icons and control edges. A test measures the palette.
- **R17. One font, one icon family.** Inter at four sizes (13, 12, 11, 10.5 caps), numbers with equal widths, outline icons drawn in the text colour.

## Behaviour

- **R18. Everything has a name.** Every action has a tooltip with its shortcut and an entry in the command palette; anything clickable can be reached from the keyboard.
- **R19. Changes are live and undoable.** They apply and show at once and come back with Ctrl Z. No Apply buttons.
- **R20. Escape goes one level out** and never loses work.
- **R21. One way to save.** A dot on what is unsaved, Ctrl S for this document, Ctrl Shift S for all. No editor has its own Save button.
- **R22. Numbers behave alike.** They drag, show unit and range, mark a value changed from its default and can reset it: use the kit's number field.
- **R23. Nothing blocks, nothing is blank.** Long work shows progress in the bottom strip and can be cancelled; an empty panel says what to do next; an error says what happened and what to do, where it happened.
- **R24. Verbs.** Buttons and menu items say what they do ("Bake probes", not "Probes").
- **R25. One kit for editing tools** (owner, 2026-11-27). A tool is a name, an icon, a key, options and, when it builds something, a preview that waits for Apply. It goes in the tool rail down the viewport's left edge (lit while chosen or while its key is held), its options in the Tool tab in the inspector's place, and Apply (Enter) and Cancel (Escape) in the confirm bar at the bottom of the view; never a bar of numbers along the bottom. The level and every creator fill the same rail, and a creator draws on a dark background without sky.
- **R26. One card for every section** (owner, 2026-11-27). A panel is built from panel cards, as the inspector shows a component: a 24 px header with a chevron, the design's icon, the title, the card's actions and its More menu, over rows indented 26 px, under the icon, whose labels share one column, 96 px or as wide as the card's longest label. Values follow the panel's width; as it narrows, labels give way first and read whole in their tooltip. No view builds a section of its own; a test fails on one.
- **R27. Refusals are toasts** (owner, 2026-11-28). When a tool can't do what was asked (stairs with no storey above, an opening on no wall), a toast at the top of the viewport says why and what to do instead, in a sentence, and goes after a few seconds or on a click; at most three show. Nothing is refused silently, and a refusal never opens a dialog. A tool that works says so in its own tags, not in a toast.
- **R28. One timeline kit for everything with time** (owner, 2026-11-28). A ruler, lanes, a transport, a fader or a meter is the kit's (`Shell/Controls/Timelines`, `Shell/Controls/Mix`, over `Core/Timelines`), whatever it counts (bars, hours, seconds); a view never draws its own. One ruler with the position chip, lanes whose items are drawn by registered painters, one overlay for bands and the position line, one transport bar, one channel strip; tabs and filters are a button group, long lists an item list, filters with counts a pill filter. A test fails on a ruler, transport, fader or meter defined outside the kit. The look is the mockups' (`Design/Timeline.md`), measure for measure.
- **R29. A list stands apart from its settings** (owner, 2026-12-09). A list in a panel card is the kit's `RowList`: its rows on a well a shade darker than the panel (`EditorListBrush`), the names of its columns, when it has them, at the well's head, and its add button at the well's foot, under its last row and above the chosen row's settings. Rows may hold values (a joint with its share, a level with its distance, a condition); such a list chooses no row. A card that is nothing but its list (the references viewer's) and the outliner's trees fill their place instead. A test fails on an add button after a list in a panel card.
- **R30. Bars never cover each other** (owner, 2026-12-09). The bars along a view's edge share one `OverlayBars` panel: each keeps to its side (left, right, or the middle, which shrinks first), and as the view narrows a bar that no longer fits moves to the next row, and a bar wider than the whole view folds to its icons (its buttons' words and faint labels hidden, their tips kept) until there is room again; what lies under the bars follows their height. No bar is placed by a fixed margin beside another.
- **R31. Joints are chosen in one field** (owner, 2026-12-09). A row naming joints is the kit's `JointField`, its `Selection` set where it is used, so a row can only hold what it allows: one joint, several (toggled in the shared joint picker, which stays open), or a chain (its root, then its end among the root and the joints below it; the joints between are the chain). Each offers the viewport pick (a chain's root, then its end). No chips or hand-made pickers for joints; a list of joints with values per joint is a `RowList`.
- **R32. Editors stack, with one bar at the bottom** (owner, 2026-12-20). Opening an editor (a shape, a building, a creation) puts it over the one open, which hides until it closes; closing it gives back the one under it as it was. Every editor that can be left has the same bar at the bottom middle of the view: the names of the editors under it, each going back to it, its own name and buttons, and Leave (Escape). No editor puts its way back anywhere else. A panel whose cards fall into groups shows one group at a time on a side rail (`SideRail`), as the Character tab does.

## Before a new feature is built

1. Write its flow as numbered steps, today and proposed.
2. Draw it from the kit's components; if none fits, the new component joins the kit first.
3. Check it against R1 to R32 and write down any exception with its reason; the owner approves the design.
4. The pull request carries before and after screenshots.

Rules the code enforces today are tests; the rest are checked in review. Rules not yet enforced (R3, R17, R18) become tests in the theme and kit steps of the redesign.

## The kit's shared controls

What every editor view builds from (rule R28); the measures are in `Design/Timeline.md`.

| Control | Where | What it is |
| --- | --- | --- |
| `TimeRange` | `Core/Timelines` | The times a view shows across its width: pan, zoom about a point, frame, map between time and pixels. Shared by everything drawn over the same times. |
| `ITimeScale` | `Core/Timelines` | What a ruler counts: `BarScale` (bars and beats, phrases as sections), `HourScale` (the day, repeating), `SecondScale`. Gives the ticks, the snap step and the position's text. |
| `TimelineViewModel` | `Core/Timelines` | A range, a scale, lanes of items, regions, the cursor and the playhead; `TimelineEdit` turns the pointer and keys into moves, resizes, creates and deletes, which an `ITimelineEditor` applies. |
| `TimeRuler` | `Controls/Timelines` | 24 px: ticks, labels, sections bold, region tabs and the position chip; pressed or dragged it moves the cursor (snapped unless Alt), wheel zooms, Shift pans, the middle button drags. Given `SecondsPerUnit`, a 16 px strip of seconds over it holds the position's handle, which a press or drag there moves. |
| `TimelineLanes` | `Controls/Timelines` | The lanes' rows with the scale's grid; each item drawn by the `ILaneItemPainter` registered for its kind (`ClipPainter`, `FillPainter`, `MarkerPainter`, `KeyPainter`). The wheel zooms the time, Shift pans (`TimelineInput.Read`, the mapping every timeline shares: Ctrl scales lanes, Alt scrolls), the middle button drags the view (`TimelinePan`); X or Delete removes the picked items and Ctrl with them the wholes they are part of; a double click on a free lane and the right button ask the owner (`EmptyDoubleClicked`, `MenuRequested`). An item's `Warning` is drawn as a corner in the warning yellow (`EditorWarningBrush`) and shown as the tooltip over it (R15). |
| `TimelineOverlay` | `Controls/Timelines` | Over the lanes, not hit: region bands (live, queued, idle), the draft and the position line. |
| `LaneHeader` | `Controls/Timelines` | A lane's header: a 3 px edge in its tint, icon, title, note, buttons and its own rows; a sub lane indents 22 px. |
| `Transport` | `Controls/Timelines` | The 34 px bar over an `ITransport`: play or pause, stop, loop, the position (15 px semibold), the clock time, then the editor's fields (`transportField`: 22 px, its name faint) and tools. |
| `TriggerButton` | `Controls/Timelines` | A 24 px trigger for a cue or a shot: a 16 px key box, the icon, the name and a note; washed while idle, filled while live, dashed and glowing while queued. |
| `BeatPulse` | `Controls/Timelines` | The one clock queued things pulse on. |
| `ChannelStrip` | `Controls/Mix` | An 88 px mixer strip: the name under a 3 px tint, fader, two meters and the dB scale, the route, gain, mute and solo; a bus strip in bold; at 55% while its mixer marks it `IsSilent`; its meters hold the peak as a line (`PeakHold`, red when `IsClipped`), and clicking one runs `ResetHoldsCommand`. `Fader`, `LevelMeter`, `FaderScale` and `GainBar` are its parts. |
| `ButtonGroup` | `Controls/Timelines` | Joined tabs on a 26 px bar, the chosen one raised with an accent bar at its foot; with `chips`, rounded filters. |
| `ItemList` | `Controls/Lists` | A list with Ctrl and Shift clicks, Ctrl+A and a right-click that keeps the selection (`ListSelection<T>`), with tick and dash marks in menus (`SelectionMarks`). |
| `PillFilter` | `Controls/Lists` | A wrapping row of 20 px pills with counts, one or several chosen, and an add pill. |
| `RowList` | `Controls/Lists` | A list in a panel card (R29): rows on a darker well, an optional head (`Header`) and an add button at its foot (`AddText` with `AddCommand`, `AddClick` or `AddFlyout`); rows of values (`IsSelectable` false) take no choice. |
| `OverlayBars` | `Controls` | The bars along a view's edge (R30): left, right and middle (`OverlayBars.Side`), the middle shrinking to its `MinWidth`, a bar that does not fit moving to the next row, a bar wider than the view folded to its icons (`compact`). |
| `JointField` | `Assets/Characters` | A row's joints (R31): `Selection` `Single` (`Joint`), `Several` or `Chain` (`Joints`), shown as the joint, the names, or root → end with the count; opens the shared joint picker and offers the viewport pick. |
| `SideRail` | `Controls` | A panel's groups down its left side (R32): an icon and a name for each (`IconOf`, `NameOf`), one chosen; the Character tab's categories and the Architect's Tool, Selected and Storey. |
