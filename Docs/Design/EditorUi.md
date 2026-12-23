# Editor UI rules

Rules for every new piece of editor interface (owner brief and approval, 2026-11-26): maximum working area, thin borders, frequent actions as small overlay buttons on the viewport, warm colours (no neutral grey), things in categories, never a long list to scroll. Godot is never a reference for the look. The design, mockups and palettes are in the design document "Editor redesign: plan and design"; read it before designing UI.

The picture comes first, hands stay on the picture, the look is warm and calm, categories replace lists, and each thing has one place.

**Before changing the UI, open the [approved interactive Inspector study](Inspector.html) locally.** Use the [opening board](Images/inspector-openings.png) and [wall, bevel and material board](Images/inspector-tools.png) for side-by-side review. These are the visual standard, not runtime assets. The example project, values, lighting, study navigation and reset controls illustrate the design; the game and its editor commands decide which data and operations exist.

## Space

- **R1. The picture comes first.** A feature never takes viewport area for good: it lives in the side column, in a dock that closes, or as an overlay button. The viewport keeps at least 79% of a 1920 x 1080 window in the default layout.
- **R2. Hairlines only.** Dividers are 1 px in the Line colour. Use the stronger Control Edge for an input, unchecked box or switch whose boundary identifies it as a control (R16). No frames, gaps between panels, shadows on docked panels or boxes inside boxes. Group with spacing: 2 px inside a group, 8 px between groups.
- **R3. Sizes come from the kit.** 22 px rows, 30, 26 and 24 px bars, 3, 4 and 6 px corners. A test fails on a size written into a view.
- **R4. Nothing is cut off.** At the default layout labels and numbers show in full; a long name is shortened in the middle and has a tooltip.

## Placement

- **R5. Frequency decides the place.** Many times a minute: an overlay button on the viewport with a shortcut. Many times an hour: the side column. Less often: the command palette or a menu.
- **R6. Everything opens in place.** A form is a tab in the context panel, a canvas is a document tab, anything with a timeline goes in the bottom dock, a creation opens in the viewport with the editor bar (R32). No new window; no modal dialog except to confirm losing work.
- **R7. Only what is relevant.** The context panel shows the tabs that belong to the selection, brought to the front.
- **R8. One place for each value.** A value is edited in one place; anywhere else links there.

## Organisation

- **R9. No long lists.** A flat list never passes 12 rows. Group into named sections, tabs or a rail, at most 7 groups.
- **R10. What can grow can be searched.** Assets, entities, components, settings and nodes each have a search box.
- **R11. Categories use the owner's words** (Sun, Sky, Fog, Weather, Grade), not the code's structure.
- **R12. Folded sections speak.** A closed section says what it holds in one line. Common values first; rare ones under More.

## Colour and type

- **R13. Colours come from the theme.** No colour is written into a view; a test fails on one.
- **R14. Warm and quiet.** Surfaces stay nearly colourless and warm. One accent marks selection, focus, unsaved work and the single primary action on screen.
- **R15. A colour means one thing.** Accent, green (running, done), yellow (warning, in progress), red (error, delete), blue (reference), X/Y/Z (axes only). A kind of asset may carry a tint beside an icon and a name; colour is never the only signal.
- **R16. Contrast.** 7:1 for primary text, 4.5:1 for all other text, 3:1 for icons and control edges. A test measures the palette.
- **R17. One font, one icon family.** Inter at four sizes (13, 12, 11, 10.5 caps), numbers with equal widths, icons drawn in the text colour (outlines by default, filled for Play and Stop). At toolbar size the shape must tell the action apart from its neighbours and distinguish its states, without colour or a tooltip. Check the actual controls side by side, both idle and selected; an enlarged drawing alone is not enough.

## Behaviour

- **R18. Everything has a name.** An icon-only action keeps its accessible name. Every action has a tooltip with its shortcut and an entry in the command palette; anything clickable can be reached from the keyboard.
- **R19. Changes are live and undoable.** They apply and show at once and come back with Ctrl Z. No Apply buttons.
- **R20. Escape takes one action.** In the level viewport, cancel the active operation first, then put an armed tool down to Select, then deselect everything at the current level (objects, mesh elements or building parts). Stop there: Escape never leaves Composition, Greybox, Landscape, Mesh or Architect. The Character Tool still uses Escape to leave.
- **R21. One way to save.** Ctrl+S saves what is shown; Ctrl+Shift+S is **Save assets** and never saves the level. The unsaved count opens a keyboard-accessible list of paths without writing anything. Only **Save All** writes the level first, then the assets. Drive the count, list, file tabs and tile dots from the same pending files, including settings beside an image or model. A failed write leaves that file and any not yet attempted marked for retry. No editor has its own Save button.
- **R22. Numbers behave alike.** Drag only the leading grip. The number is for selecting and typing. Show the unit and any range, and mark and allow reset where a default is known. Use the kit's number field.
- **R23. Nothing blocks, nothing is blank.** Long work shows progress in the bottom strip and can be cancelled; an empty panel says what to do next; an error says what happened and what to do, where it happened.
- **R24. Verbs.** Buttons and menu items say what they do ("Bake probes", not "Probes").
- **R25. One kit for editing tools** (owner, 2026-11-27). A tool is a name, an icon, a key, options and, when it builds something, a preview that waits for Apply. It goes in the tool rail down the viewport's left edge (lit while chosen or while its key is held), its options in the Tool tab in the inspector's place, and Apply (Enter) and Cancel (Escape) in the confirm bar at the bottom of the view; never a bar of numbers along the bottom. The level and every creator fill the same rail, and a creator draws on a dark background without sky.
- **R26. One card for every section** (owner, 2026-11-27). A panel is built from panel cards, as the inspector shows a component: a 24 px header with a chevron, the design's icon, the title, the card's actions and its More menu, over rows indented 26 px, under the icon, whose labels share one column, 96 px or as wide as the card's longest label. Values follow the panel's width; as it narrows, labels give way first and read whole in their tooltip. No view builds a section of its own; a test fails on one.
- **R27. Refusals are toasts** (owner, 2026-11-28). When a tool can't do what was asked (stairs with no storey above, an opening on no wall), a toast at the top of the viewport says why and what to do instead, in a sentence, and goes after a few seconds or on a click; at most three show. Nothing is refused silently, and a refusal never opens a dialog. A tool that works says so in its own tags, not in a toast.
- **R28. One timeline kit for everything with time** (owner, 2026-11-28). A ruler, lanes, a transport, a fader or a meter is the kit's (`Shell/Controls/Timelines`, `Shell/Controls/Mix`, over `Core/Timelines`), whatever it counts (bars, hours, seconds); a view never draws its own. One ruler with the position chip, lanes whose items are drawn by registered painters, one overlay for bands and the position line, one transport bar, one channel strip; tabs and filters are a button group, long lists an item list, filters with counts a pill filter. A test fails on a ruler, transport, fader or meter defined outside the kit. The look is the mockups' (`Design/Timeline.md`), measure for measure.
- **R29. A list stands apart from its settings** (owner, 2026-12-09). A list in a panel card is the kit's `RowList`: its rows on a well a shade darker than the panel (`EditorListBrush`), the names of its columns, when it has them, at the well's head, and its add button at the well's foot, under its last row and above the chosen row's settings. Rows may hold values (a joint with its share, a level with its distance, a condition); such a list chooses no row. A card that is nothing but its list (the references viewer's) and the outliner's trees fill their place instead. A test fails on an add button after a list in a panel card.
- **R30. Bars never cover each other** (owner, 2026-12-09). The bars along a view's edge share one `OverlayBars` panel: each keeps to its side (left, right, or the middle, which shrinks first), and as the view narrows a bar that no longer fits moves to the next row, and a bar wider than the whole view folds to its icons (its buttons' words and faint labels hidden, their tips kept) until there is room again; what lies under the bars follows their height. No bar is placed by a fixed margin beside another.
- **R31. Joints are chosen in one field** (owner, 2026-12-09). A row naming joints is the kit's `JointField`, its `Selection` set where it is used, so a row can only hold what it allows: one joint, several (toggled in the shared joint picker, which stays open), or a chain (its root, then its end among the root and the joints below it; the joints between are the chain). Each offers the viewport pick (a chain's root, then its end). No chips or hand-made pickers for joints; a list of joints with values per joint is a `RowList`.
- **R32. Editors stack internally, with one bar at the bottom** (owner, 2026-12-22). Opening an editor (a shape, a building, a creation) hides the previous one. The bar at the bottom middle of the view shows only the current editor's icon, name, actions and Leave with its shortcut (Tab for Mesh and Architect, Esc for a creator). Leaving closes just that editor and restores the previous one as it was. A panel whose cards fall into groups shows one group at a time on a side rail (`SideRail`), as the Character tab does.

## Inspector standard

The property variant of R3 and R26 uses a 32 px card header, 12 px side insets and 25 px number fields. Keep the subject and context at the top, then show the drawing beside the decision it explains. Use the warm theme's hairlines, subdued labels, light values and amber selection. A panel is still part of the dock: no mock window chrome, shadow or study toolbar.

- **One row, one decision.** Put alternatives such as Perspective and Orthographic in one named segment group. Hide irrelevant values without clearing them. Fold large collections under their own names with counts, not nested `Item 0` cards. Coordinates use the part's real identity. Send topology changes to the editor that can keep references valid.
- **Numbers.** Align values right. Keep the unit outside the editable text. Give the grip a coloured leading strip and a letter for X/Y/Z, R/G/B or L/R; use six gold dots for a scalar. Keep text selection, keyboard input and horizontal scrubbing distinct. Shift adjusts finely, Ctrl coarsely. Escape cancels the current edit, not the containing tool. A completed scrub of a saved property is one undo step.
- **Links.** A chain changes the *next edit*, never the current data. Use independent links for the upper and lower pairs of corners. Scale keeps proportions, not identical values. Undo or cancel the whole edit, including the linked fields. The linked and unlinked glyphs must be distinguishable without colour.
- **Previews.** Label a wall's chord separately from its segmented length. Show opening dimensions, an actual leaf and its motion for a door, and unobstructed passage for a doorway. Use the game's frame convention, not arithmetic copied from the study. Show the bevel section and edge together. Share the material renderer's result and distinguish local overrides from inherited and default values. Label the View sky as an illustration of the base mood, not the rendered scene or a Day key.
- **Colour.** Show a swatch and a route to named linear channels. The display chip, hex text and picker use sRGB; reading or focusing them must never quantise the source. Edit only the channels the user changed.

**Review the actual Avalonia controls** at 240, 320 and 420 logical pixels in the resizable side column, and at the real width of fixed panels. Compare with the study at normal scale. Check long labels, signed and fractional values, expanded RGB, both link states, selected and folded rows, and smaller window heights. Values must remain readable: move the group below the label and then stack cells rather than clipping them. Check keyboard traversal and names as well as pointer input. Exercise a typed edit, cancelled and completed drags, undo/redo, selection changes, search and resize. Confirm the same document and part are edited, untouched data survives, and opening a panel never dirties it.

## Approved toolbar symbols (2026-12-22)

- **Architect rail.** Read the marks as a floor plan. Wall is two parallel lines capped at both ends. Push wall adds arrows perpendicular to the wall; Split wall marks the new point in the middle. Arc shows the two ends and the bend. Opening leaves a clear gap; Door or window adds a leaf and swing arc in that gap. At 15 px on a 26 px button, the gap, split point and three arc points must survive selection.
- **Play.** Keep the amber split button icon-only. A filled triangle means **In editor** (current scene); a separate up-right arrow beside it means **Standalone** (saved scene in another window). Both halves take keyboard focus. The chevron and Ctrl+K offer the same named choices. Choosing one launches it and sets the target for the main button, F5 and the palette's **Play**. When edits are pending, explain beside Standalone that it omits unsaved scene edits. During in-editor play, a filled square replaces the split button: Stop (Shift+Escape). These marks belong to the top bar, not the timeline transport.
- **Window and viewport.** The hammer compiles and reloads (Ctrl+Alt+F11). Attach a chevron to the eye for Show and to the half-shaded circle for Shading. The gamepad toggles Game View (Numpad 0); it has no menu. Do not show unsupported actions.
- **Landscape (R20, R30, R32).** The rail has Select and one button a group of tools, never the tools themselves; the chosen group's tools, eight at most, are named chips in a strip after the mode bar. The gizmo's bar gives way while a tool is in hand. The brush is an amber ring draped on the ground, a fainter one where it starts to fade, and a short upright along the ground's normal. Its Tool tab keeps three rail tabs, Tool, Layers and Ground, whichever tool is in hand; a tool of another system puts its own cards under the Brush card. A scene without a ground opens on Ground with one amber action, Create ground, and its first tool in hand after it. Hints are in the status bar and on the header's tooltip, never in the panel. A shape drawn by points shows its handles in the view, on the hot point only (width, and for a river depth and speed), and still water one arrow for its level; a number shows beside a handle only while it is dragged. Looks are chosen from pictures with their names under them, the chosen one ringed and named on the card's header. Plants are too, several at once, each cut out on `EditorTilePictureBrush`, a ground light enough for a dark tree; there the Brush card is folded at first, its numbers on its header, so the palette is seen without scrolling.
- **Viewport navigation (R20, R32).** Tab from Composition enters Greybox, keeping selected shapes and buildings. Tab there edits the primary selection or, with nothing selected, returns to Composition. Tab or the exit arrow in Mesh or Architect returns to Greybox with the object selected. Ctrl+Tab goes to the next of the three modes, Ctrl+Shift+Tab to the one before. In Landscape, Tab takes the tool that edits the selection. Double-click edits directly. Never apply or discard an unfinished operation as a side effect of navigation, and keep completed edits undoable without saving.

## Responsive layout checks

Check the default layout at 1920 x 1080 (R1), then open the docks at 1440 x 840 and 1280 x 720. Measure in logical pixels, including at high display scaling.

- **Character > Files (R4).** With a body assigned, size the actions to their labels at the default 320 px side width. As the column narrows to 240 px, fold Export to its tray arrow first, then wrap the actions. Keep Open in Blender named. Shorten paths in the middle and show the full path on hover or keyboard focus.
- **Day (R4, R15).** Check all [five groups and curve markers](Timeline.md#day-dock) at the default and minimum widths.
- **Title and editor bars (R4, R6, R32).** Collapse command search to its icon and Ctrl+K hint. When tabs run out of room use Open documents, showing the current title and listing full keys so two files with the same name remain distinct. Keep the unsaved count, Play and window buttons clear. Beside a graph, fit the current file into the remaining pane; shorten the name before dropping the extension or the exit action.
- **Bottom docks (R1, R30).** Reserve 300 px of scene height where possible. If the requested heights exceed the remaining space, show the most recently chosen dock and a single row of tabs. Count the tabs in the budget. Cap the visible height, never the saved preference. Restore the stack when it fits, without resetting the selection or hour.
- **Content (R20).** Ctrl+Space opens a temporary search in place of the lower docks. Escape clears a search before closing the drawer, and closes it before the viewport handles Escape. Pin Content for repeated browsing. A scene click or successful drop dismisses only temporary Content; let menus, drags, renames and imports finish first.
- **Browsing (R4, R10, R23).** Use compact rows for folders. Drop the parent trail before the current folder, replace chips with a selector showing the active filter, and put errors below the header. Keep search and Close reachable. On a long scroll, recycle previews without transferring selection to another file; distinguish loading, failure and an unsupported type. The temporary drawer covers the previous dock area without resizing the scene. Drag feedback is live; persist the last size on release, capture loss or close.
- **Search (R8, R10).** Parts keeps the viewport selection by kind and identity. A filter cannot retarget Delete or hide part of a multi-wall deletion. In Ctrl+K, show commands before file results are ready. Search the current snapshot, not the drawer's current filter. A lighting result names the destination file and distinguishes a Day key at the current hour from the base mood in View. Focus the existing input without changing its value or history.

## Before a new feature is built

1. Write its flow as numbered steps, today and proposed.
2. Draw it from the kit's components; if none fits, the new component joins the kit first.
3. Check it against R1 to R32 and write down any exception with its reason; the owner approves the design.
4. The pull request carries before and after screenshots.

Rules the code enforces today are tests; the rest are checked in review. Rules not yet enforced (R3, R17, R18) become tests in the theme and kit steps of the redesign.

## The kit's shared controls

Use the Inspector standard above for properties and [Timeline](Timeline.md) for time-based controls (R28).

| Control | Where | What it is |
| --- | --- | --- |
| `PropertyHeader`, `PanelCard`, `PanelRow` | `Controls` | Subject and context, folding sections and aligned label/value rows. Use the `properties` class on a property view. |
| `NumberStrip` | `Controls` | Equal cells that stack when the row runs out of space. |
| `DragNumberBox`, `ColorFieldView` | `Inspector` | Grip, text and unit; display swatch, precise channels and picker. Use `FieldFactory` and the application's field templates for game-defined properties. |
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
| `ButtonGroup` | `Controls/Timelines` | Joined tabs on a 26 px bar, the chosen one raised with an accent bar at its foot; with `chips`, rounded filters; with `segments`, mutually exclusive property choices. |
| `ItemList` | `Controls/Lists` | A list with Ctrl and Shift clicks, Ctrl+A and a right-click that keeps the selection (`ListSelection<T>`), with tick and dash marks in menus (`SelectionMarks`). |
| `PillFilter` | `Controls/Lists` | A wrapping row of 20 px pills with counts, one or several chosen, and an add pill. |
| `RowList` | `Controls/Lists` | A list in a panel card (R29): rows on a darker well, an optional head (`Header`) and an add button at its foot (`AddText` with `AddCommand`, `AddClick` or `AddFlyout`); rows of values (`IsSelectable` false) take no choice. |
| `OverlayBars` | `Controls` | The bars along a view's edge (R30): left, right and middle (`OverlayBars.Side`), the middle shrinking to its `MinWidth`, a bar that does not fit moving to the next row, a bar wider than the view folded to its icons (`compact`). |
| `JointField` | `Assets/Characters` | A row's joints (R31): `Selection` `Single` (`Joint`), `Several` or `Chain` (`Joints`), shown as the joint, the names, or root → end with the count; opens the shared joint picker and offers the viewport pick. |
| `SideRail` | `Controls` | A panel's groups down its left side (R32): an icon and a name for each (`IconOf`, `NameOf`), one chosen; the Character tab's categories and the Architect's Tool, Selected and Storey. |
