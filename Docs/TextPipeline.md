# How text is drawn

This note describes the path a string takes from the game to the screen, and
where each Arabic problem is solved. It is meant for anyone changing the text
code, and for translators who want to know which strings they may store in
reading order.

## Two kinds of Arabic text

RimWorld draws with Unity's legacy IMGUI text, which has no shaping and no
bidirectional ordering. Anything Arabic has to be prepared before it reaches
`Text.CalcSize` and `Widgets.Label`. There are two ways a string can arrive:

* **Visual** — already shaped into presentation forms (U+FB50–U+FDFF,
  U+FE70–U+FEFF) and already in display order. This is what the Arabic
  translation files contain, because they were produced for a renderer that
  does nothing. Reversing such a string again would turn it back to front.
* **Logical** — plain Arabic letters in reading order. This is what a keyboard,
  another mod, or a translation written for a modern engine produces.

`DisplayText.Classify` decides which of the two a string is, and reports
`Mixed` when it finds both. The distinction is the single most important rule in
the pipeline: **visual text is never reordered or reshaped**, because the work
was already done by whoever produced it, and doing it twice is what flips
numbers and English names.

## The pipeline

1. **Placeholders and tags are protected.** `{0}`-style arguments and rich-text
   tags become private-use characters so that shaping and reordering treat them
   as opaque objects rather than as letters. Private-use characters are neutrals
   in the bidirectional algorithm, so a tag between two Arabic words does not
   split the run.
2. **The text is normalized once per paragraph.** `DisplayText.Normalize`
   shapes logical Arabic (`ArabicShaper.Shape`) and then orders it
   (`UnicodeBidi.Reorder`), and returns the paragraph direction along with the
   text. Visual text passes through untouched; mixed text is shaped in place,
   keeping the layout its producer chose.
3. **The wrapped lines are measured and broken** by `LineWrapper`, which now
   takes the direction as an argument instead of guessing: a right-to-left
   paragraph breaks from the right and keeps Latin runs such as colonist names
   on one line, a left-to-right paragraph breaks from the left.
4. **Placeholders and tags are restored**, and the pre-placed harakat of the
   mod's fonts are substituted (`HarakatMapper`) after wrapping, since they are
   zero-width glyphs that must not affect measurement.

Shaping before wrapping matters: a line is broken by measuring the glyphs that
will actually be drawn, so the string has to be final before it is measured.

## Direction comes from the text

`UnicodeBidi.ParagraphLevel` implements rule P2/P3 of the Unicode Bidirectional
Algorithm: the first strong character decides. The level is computed once, in
`Normalize`, and everything downstream — wrapping, and the optional alignment —
uses that one answer rather than counting words or assuming Arabic means
right-to-left.

Punctuation needs no special cases. Brackets are mirrored by the algorithm
itself (rule N0 with the BidiBrackets data), so `(مرحبا)` comes out with the
parentheses the right way round, and a trailing full stop moves to the left end
of an Arabic line because that is where the end of the line is.

## Measurement must match drawing

The largest source of clipped and overlapping labels is measuring one string and
drawing another. `Patch_TextCalcSize` runs the same normalization over the text
`Text.CalcSize` is given, keyed by content in `NormalizedTextCache`, so a
measurement sees exactly the string the label will draw. Text the mod has
already normalized passes through unchanged (it is visual by then), so the patch
costs a cache lookup and nothing else.

## Alignment

Ordering puts the characters in the right order inside a line; it does not move
the line inside its rectangle. `Patch_LabelAlignment` does that second job: for
right-to-left text it flips a left anchor to its right equivalent for the
duration of the draw and restores it in a finalizer. It is a layout pass, off by
default, because RimWorld's windows are laid out for left-to-right text and
right-aligning every label moves text inside them.

Flipping the anchor is not enough where the game's rectangle was laid out for
text that starts on the left. Two habits break:

* **Reserved room.** `RadioButtonLabeled`, `CheckboxLabeled` and
  `CheckboxLabeledSelectable` draw a 24 px box over the *right* end of the
  rectangle their label gets. Right-aligned text ran underneath the box and its
  first letters were hidden (the difficulty and storyteller options).
* **A margin on the wrong side.** `ButtonTextSubtle` (the bottom tab bar and the
  architect menu) moves its label in by a left margin but keeps the full width,
  so the label's rectangle sticks out of the button by that margin.
  Right-aligned text ended in the overflow and was cut off by the next button or
  the window edge, losing the first letter or two of every word.

`Patch_WidgetLabelFrames` announces these widgets to `LabelLayout` just before
they draw, and `Patch_LabelAlignment` asks `LabelLayout.Fit` for the rectangle to
use once it has decided to right-align: clear of the box for a checkbox or radio
button, and inside the button with the same margin on the right for a subtle
button. The announcement serves one label, is cleared in a finalizer, and is
only asked for by a label that really was right-aligned, so English and centred
text never move. Only the copy of the rectangle that the label receives is
changed.

## Dashes and colons the game adds at run time

The translation stores a phrase in visual order, and the game builds lines around
it while it runs, in reading order for a left-to-right language:

```
"- " + phrase + " x800"     the scenario's starting items
phrase + ":"                "Start with:", "Map affected by:"
```

The pieces the game adds are plain ASCII, so they land on the wrong end of the
visual string: the dash at the left edge of a line that is read from the right,
the colon at the right end of a phrase that ends on its left. The bidi algorithm
cannot see this, because the phrase is already ordered and the dash is a separate
string.

`DisplayText.MirrorRuntimeAffixes` recognises the two shapes and moves the pieces
where the bidi algorithm would have put them for the same line in reading order:

```
"- phrase x800"  ->  "x800 phrase -"     dash at the right edge, amount at the left end
"phrase:"        ->  ":phrase"           colon at the left end
```

It only acts on a line that really contains Arabic, on a dash that leads the line
and is followed by a blank, on an `x800`-style amount after such a dash, and on a
colon that directly follows an Arabic letter at the very end. A phrase the
translation ordered correctly has its full stop and closing colon at the left, so
it never matches and is returned unchanged. The result is stable when applied
twice, which matters because text is measured again after it has been drawn.

The test suite checks the repair against the real algorithm: the same line stored
in reading order goes through `UnicodeBidi` and must come out exactly as the
visual line does after the repair. The repair can be turned off in
*Options > Mod settings > Arabic Support > Layout*.

## What translators should do

Store strings in reading order (logical) whenever you can: the pipeline shapes
and orders them, and punctuation, numbers and embedded English all fall into
place. The existing translation stores visual text and keeps working exactly as
before; the pipeline simply leaves it alone.

Strings built at runtime are the one case ordering cannot fix by itself. If a mod
concatenates a dash and a label, the dash is its own string and no algorithm can
know it belongs at the other end of the neighbour. The two common shapes (a
leading list dash with an amount, and a closing colon) are repaired for visual
text as described above; anything else needs the translation to provide the whole
phrase, which the logical path supports end to end.

## Tests

`Tests` is a plain console project with no test framework:

```
cd Tests
dotnet run            # the whole suite
dotnet run compare    # read strings on stdin, print their visual order
```

The suite covers paragraph direction, reordering, shaping, the visual/logical
round trip, world classification and normalization, and is checked against an
independent implementation (`python-bidi`) over several thousand generated
strings. `Source/TextInput/BidiData.cs` is generated from the Unicode Character
Database by `ucd/generate.py`; do not edit it by hand.
