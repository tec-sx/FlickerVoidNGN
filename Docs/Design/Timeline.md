# Timeline kit

The design of everything with time in the editor (rule R28 of `EditorUi.md`, owner 2026-11-28): the music editor's arrangement, the Day dock and the shot timeline share one ruler, one lane surface, one transport and one mixer strip. The approved mockups are the spec, measure for measure; the views that are not built yet (cues, fills and shots in the arrangement, issues #376 to #378) are drawn from the same controls.

![Cue regions](Images/timeline-08-cue-regions.jpg)

![Cues, fills and shots](Images/timeline-09-cues-fills-shots.jpg)

![A clip's sound group](Images/timeline-10-clip-sound-group.jpg)

## Type and colour

- Text is the editor's (Inter), 12 px; labels in rulers and lane notes 10.5 to 11 px; the transport's position 15 px semibold with a little letter spacing.
- Surfaces: input `EditorDeepBrush`, base `EditorFrameBrush`, panel `EditorPanelBrush`, raised `EditorControlBrush`; text, muted and hint as the theme's. Sub lanes and raised lanes sit on `EditorRaisedLaneBrush`.
- Tints: layers take `EditorTrack1` to `EditorTrack6` (#F5A639, #E27641, #F26A5D, #C9B957, #63B5B4, #DF84A8), cues `EditorCue1` to `EditorCue8` (#56D1A3, #D892E8, #58B0FF, #E7B643, #8CC36D, #E27641, #F08698, #63B5B4), and ink on a filled tint is `EditorCueInk` (#1A1208). Washes mix a tint into the ground in Oklab (`ThemeColors.Mix`, the CSS `color-mix` of the mockups).

## Ruler

- 24 px. Labels where they are 28 px apart or more (bars from 1, hours as `HH:00` from 90 px, seconds from 56 px); a phrase's first bar, midnight and the whole seconds bold. Beats and minor lines are drawn only 12 px or more apart, and snapping takes the finest line drawn.
- The position chip: 44 by 15 px in the accent, the position's text in accent ink, over the position line. Keep the chip inside the ruler at either end. Omit tick text within 2 px of the chip, not the ticks or snap points. Times outside a repeating scale's period (before 00:00, after 24:00) are shaded.
- Region tabs ride the ruler: a 78% wash of the region's tint with ink, its key, name and length.

## Lanes

- A lane is 84 px, a sub lane 30 px. Rows carry the scale's grid: sections at full line colour, majors at 55%, minors at 22%.
- Clip: 5 px inset, radius 3, a 14 px title strip; body 20% of the tint, border 55%, title 42%; a repeated pass of a loop at 72%; the waveform in the tint.
- Fill: 3 px inset, 5 px stripes at 135 degrees, its name bold and centred with a halo; a 2 px ring when selected.
- Marker: a 9 px diamond with its label, its icon (10 px) before the label when it has one. Key: a diamond on the lane's middle.
- A warning (`TimelineItem.Warning`, the reason an item can do nothing as it stands): a 9 px triangle in the warning yellow filling the item's bottom right corner, and the reason as the lanes' tooltip while the pointer is over it (R15).
- Bands over the lanes: a live region 9% of its tint with an inner outline; a queued one dashed 2 px with a glow that pulses on the beat; an idle one at 55% of the base with a 38% tab.
- Lane header: a 3 px edge in the lane's tint, icon, title semibold, note, buttons, and its own rows under them; a sub lane indents 22 px and hides its rows.

## Wheel

- Over the lanes and the ruler the wheel zooms the time about the pointer, Ctrl with it makes the lanes taller or shorter about the pointer (in whole pixels, the headers with them), Shift with it pans, and Alt with it, or the wheel over the lane headers, scrolls the lanes up and down (owner, 2026-11-28). `TimelineInput.Read` is the one mapping every timeline answers.

## Transport

- A 34 px bar on the panel colour with a line under it: play (22 px, filled in the accent; pause while playing), stop (twice back to the start), loop, the position (15 px semibold) and the clock time faint, then the fields, then the tools at the far end.
- A field is 22 px, radius 4, on the input colour with a line border, its name 11 px in the hint colour before its value and unit (Tempo 96 BPM, Meter 4 / 4, Phrase 4 bars, Snap Bar).

## Triggers

- 24 px, radius 5, a 16 px key box (10.5 px bold ink), the icon at 11 px, the name semibold and a note.
- Idle: a 14% wash of the tint with a 55% border. Live: filled in the tint, ink text, the repeat icon. Queued: a dashed 2 px border with a 3 px glow pulsing on the beat, the hourglass icon.

## Mixer

- A strip is 88 px: the name 22 px high under a 3 px bar in the layer's tint (a bus's name bold on the base colour), then the fader (18 px, a 18 by 9 px cap, -48 to +6 dB, 0 dB marked), two 8 px meters (green to 72%, yellow to 92%, red above) and the scale (+6, 0, -6, -12, -24 at 9 px), the route, the gain, and mute and solo (18 by 16 px). A silent strip shows at 55%: a layer that is not heard now (out, muted or soloed out) or a bus no heard layer reaches, never a quiet moment between beats (owner, 2026-11-28: strips must not flash in the rhythm). The fader and meters grow with the dock's height.
- Meters rise to a peak at once and fall back evenly on their decibel scale, 48 dB a second (full scale to the floor in a second), so they fall smoothly between hits without dropping out (owner, 2026-11-28: a little weight, not slow).
- Each meter holds its loudest peak as a 2 px line, green, red once it reached full scale; clicking a meter clears every strip's hold, and Play clears them too (owner, 2026-11-28).

## Tabs, lists and filters

- Tabs: a 26 px bar on the base colour with a line under it, tabs 25 px with a hairline between them, the chosen one on the panel colour with a 2 px accent bar at its foot. With `chips`, 20 px rounded filters, the chosen one washed in the accent with an accent border.
- Pills: 20 px, radius 10, on the raised colour with a line border, the count faint; the chosen one in the accent's wash with an accent border and a cross; the add pill dashed.
- Lists: Ctrl adds, Shift takes the run, Ctrl+A takes all, a right-click on a chosen row keeps the choice; menus mark what the choice holds with a tick (all of it) or a dash (some of it).

## Day dock

- **Group tabs.** `OverlayBars` measures the `ButtonGroup` for Sun, Sky, Fog, Weather and Grade. When the labels no longer fit, keep all five icons and the selected name. Weather has a rain cloud. Check pointer and arrow-key selection at 300 and 228 px.
- **Find a value.** In Ctrl+K the Day result names the environment file and cursor time. Select it to reveal the dock, group and existing field, retaining the hour and visible curves. The View result focuses the base mood instead. Neither action writes a key.
- **Number curves.** Above the ruler, keep each visible curve's name, value at the cursor and numbered marker, even outside its group. Repeat the number on the line. A heavier stroke and bold name identify the active curve. Check that two crossing curves can be traced in greyscale after changing groups.
- **Colour strips.** Show the field's display name (Sun Color, not `sunColor`) on solid backing so the label stays legible across the gradient.
