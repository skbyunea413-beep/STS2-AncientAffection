# Negative Affection and Red Options Plan

This document is the local source of truth for the insult/red-option expansion.

## Core Direction

Ancient affection can fall below 0. Negative affection is not just a lower reward state; it changes the relationship tone. The red options are hostile, abusive, or exploitative choices that grant strong rewards while sharply lowering affection.

Negative dialogue should use each Ancient's established personality instead of making everyone react the same way.

## Affection Tiers

- Positive tier 4: red options do not appear.
- Positive tier 3 or above: one option has a 5% chance to become red.
- Positive tier 2 or above: one option has a 30% chance to become red.
- Positive tier 1 or below, including neutral: one of the four options is guaranteed to become red.
- Negative tier 1: two of the four options become red.
- Negative tier 2: three of the four options become red.

Implementation note: code tiers are zero-based for positive affection, so player-facing tier 1/2/3/4 maps to internal tier 0/1/2/3.

Negative tiers:

- Negative tier 1: the Ancient has been hurt or insulted enough to visibly distrust the climber.
- Negative tier 2: the Ancient's reaction has settled into fear, contempt, or twisted satisfaction.

The fourth random-relic option counts as one of the four options for replacement.

## Red Option Presentation

Red options should be visually distinct from normal affection options.

- Use a red option color/tone.
- Use a new VFX derived from the existing affection upgrade VFX, but darker, blacker, and more ominous.
- Red option titles use an action style and should end naturally with the Korean action phrasing equivalent of "~한다".
- Choosing a red option immediately drops affection hard.

## Red Relics

Red relic rewards are strong. Their effects grow slightly as negative affection deepens.

### Blame

- Icon: skull-themed relic icon.
- Effect: remove all curses.
- Must remove even powerful special curses such as the Ascension 10 curse "Climber's Bane".
- Appears only if the player has at least one curse.

Scaling idea:

- Base: remove all curses.
- Higher negative tiers: keep the all-curse removal; add a small additional reward only if needed after testing.

### Torture

- Icon: knife-themed relic icon.
- Effect: remove 3 cards.

Scaling idea:

- Act 1: remove 3 cards.
- Act 2: remove 5 cards.
- Act 3 and later: remove 7 cards.

### Extortion

- Icon: money-themed relic icon.
- Effect: gain 550 Gold.

Scaling idea:

- Act 1: gain 550 Gold.
- Act 2: gain 950 Gold.
- Act 3 and later: gain 1350 Gold.

### Harassment

- Icon: broken-heart or common Ancient-affection relic icon.
- Effect: obtain 3 random relics.
- Random pool includes shop, common, uncommon, rare, and boss-compatible normal relic pools as appropriate.
- Excludes Ancient relics. This exclusion does not need to be mentioned in the player-facing description.

Scaling idea:

- Act 1: obtain 3 relics.
- Act 2: obtain 5 relics.
- Act 3 and later: obtain 7 relics.

## Character Concepts

### Neow

Neow initially reacts with startled hurt. As insults continue, she closes off emotionally and becomes cold. The final tone is not loud rage but ancient disappointment.

Possible progression:

- Shock: "Such words... are those truly what you came to offer?"
- Hurt: "Your voice has become something I brace against."
- Cold contempt: "I understand now. You do not seek rest. You seek something to wound."
- Final: "Go. If you fall, I will not be the hand beneath you."

Late praise after negative affection:

- Suspicious and guarded. "Now you offer gentleness? ...Too late for it to sound simple."

### Orobas

Orobas is the tragic route. At first he does not understand why the climber is cruel and protests directly. Over time he becomes frightened, apologetic, and broken down.

Possible progression:

- Shock: "Climber hit Orobas?! Do not hit! It hurts!"
- Confusion: "Orobas did bad? What bad? Tell Orobas, Orobas fixes..."
- Fear: "Do not come... no, come... no... scary..."
- Final: "Eh... euh... sorry... sorry..."

Late praise after negative affection:

- Orobas sees hope immediately, even if still afraid. "Nice words...? Orobas can believe? Just a little?"

### Nonupeipe

Nonupeipe begins offended, then uses elegance and status to turn the insult back on the climber. At high negative affection she treats the climber as filth in her space.

Possible progression:

- Shock: "Oh my... such an ugly little sound."
- Pride: "My hair has more dignity than your tongue."
- Contempt: "Insults require taste too. You have none."
- Final: "Servants! Drive this filth from my sight!"

Korean anchor line:

- "시종들아! 이 오물을 쫓아내라!"

Late praise after negative affection:

- Dismissive. "Now praise? How convenient. Do not breathe so close to my hair."

### Pael

Pael first accepts the insult as confirmation of self-loathing. Repeated cruelty turns into recognition that the climber is not honest but destructive. Final tone is wounded contempt.

Possible progression:

- Shock: "Yes... I suppose I do look like that."
- Pain: "You found the torn place and pressed it. Familiar."
- Clarity: "You do not see ugliness. You make it."
- Final: "My pieces are cleaner than the thing inside you."

Late praise after negative affection:

- Bitter. "You call me beautiful after learning where it hurts?"

### Darv

Darv initially gets defensive about the collection. As insults continue, Darv reclassifies the climber as something worthless, not worth displaying or keeping.

Possible progression:

- Shock: "What? This is precious!"
- Defensive pride: "Your eyes are cheap. They cannot appraise anything."
- Contempt: "You are not rare. You are just loud."
- Final: "Out. I do not keep trash in my collection."

Late praise after negative affection:

- Suspicious and possessive. "Now you understand value? Or are you trying to steal shine you cannot make?"

### Tezcatara

Tezcatara is hurt first, but her final response is mature, quiet condemnation. She does not become hysterical; she withdraws warmth.

Possible progression:

- Shock: "Did you truly need to say that?"
- Hurt: "An old face is not a bowl for your cruelty."
- Rebuke: "There is no youth or courage in that mouth. Only vulgarity."
- Final: "There is no tea for you. Bitter silence suits your tongue."

Late praise after negative affection:

- Quietly skeptical. "Kind words now? Sit far from me while I decide whether they are real."

### Vakuu

Vakuu is the exception. Insults do not break him down in the expected way. He reads contempt as proof of a desired dynamic and becomes amused, excited, and increasingly satisfied.

Possible progression:

- Shock turned amusement: "Ha? That was your insult? Say it properly."
- Approval: "Yes. That is it. Now you are being honest."
- Twisted satisfaction: "That look, that tone... I should write them into the contract."
- Final: "Despise me more. The more you trample me, the more surely I belong beneath you."

Late praise after negative affection:

- Disappointed or suspicious because praise interrupts the dynamic. "Praise? No, no, you were doing so well. Do not soften now."

### Tanx

Tanx treats insults as provocation, not emotional injury. He escalates into combat language. His negative route is not fear or contempt so much as challenge, impact, and violent respect.

Possible progression:

- Shock as amusement: "Ha! Strong words. Is the body as strong?"
- Challenge: "Good. Let that tongue survive the first hit."
- Dismissal: "Insults are a weak fighter's warm-up. Strike."
- Final: "Bark louder! I will answer every bit of that anger with my fists!"

Late praise after negative affection:

- Impatient. "Praise after that? Save it. Show me with impact."

## Dialogue Requirements

Red-option implementation needs at least these dialogue surfaces:

- On meeting an Ancient while affection is negative tier 1 or negative tier 2.
- Immediately after choosing a red option.
- When choosing a normal praise/affection option after affection has gone negative.

Orobas should be the only one that treats late praise as a possible rescue signal. Vakuu should treat late praise as a disappointment or interruption. Most others should react with suspicion, hurt, or contempt.

## Localization Requirements

Final implementation must update all active localization files:

- English
- Korean
- Simplified Chinese
- Japanese

Japanese should be regenerated through the existing Japanese localization generation workflow if the source map remains script-driven.

## Release Requirements

After implementation:

- Validate localization keys and format tokens.
- Build the C# project.
- Export the Godot PCK with the configured Godot 4.5.1 path.
- Sync installed mod and uploader content.
- Upload to Steam Workshop only after local validation.
