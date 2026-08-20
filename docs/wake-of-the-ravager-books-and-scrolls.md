# Dark Sun: Wake of the Ravager books and scrolls

This catalogue records every installed object definition whose stored label is exactly `Book` or `Scroll`. It transcribes each readable document page together with page-specific framing printed as part of that reading branch. General inventory prompts, failure messages, and unrelated actions elsewhere in the same handler are excluded. Object IDs are shown as positive editor resource IDs; GPL scripts encode the same objects as negative `NAME(...)` values.

Wake of the Ravager contains 16 generic `Book` definitions and six generic `Scroll` definitions. Thirteen books and five scrolls are inventory-readable. `Book` object `3250` only has a world `looktrigger`; it has no inventory-use reading handler.

Catalogue entries follow the scripts' document order. When a handler prints framing panels before a document page, those panels are folded into the following catalogue entry; `GSTR[2]`, `GSTR[3]`, and `BOOK` therefore identify source transitions but do not always become separate catalogue entries. Conditional or randomized alternatives are retained in source order. Dynamic names and pronouns are represented by placeholders such as `{reader}` and `{him/her}`.

No transcribed document page or included framing is shortened or summarized. Mid-sentence page endings continue under the next page heading. Ellipses and paired hyphens at the end of a document are part of the installed game script; the catalogue does not omit a continuation.

## Generic object inventory

| Category | Object ID | Stored label | Editor label | Inventory-readable | Extracted pages |
|---|---:|---|---|:---:|---:|
| Book | `3008` (`NAME(-3008)`) | Book | Book | Yes | 10 |
| Book | `3120` (`NAME(-3120)`) | Book | Book | No use handler/text located | 0 |
| Book | `3121` (`NAME(-3121)`) | Book | Book | Yes | 2 |
| Book | `3213` (`NAME(-3213)`) | Book | Book | Yes | 4 |
| Book | `3224` (`NAME(-3224)`) | Book | Book | No use handler/text located | 0 |
| Book | `3250` (`NAME(-3250)`) | Book | Book | World look only; no inventory use | 0 |
| Book | `30032` (`NAME(-30032)`) | Book | Red book | Yes | 3 |
| Book | `30036` (`NAME(-30036)`) | Book | Book | Yes | 3 |
| Book | `30038` (`NAME(-30038)`) | Book | Brown book | Yes | 1 |
| Book | `30043` (`NAME(-30043)`) | Book | Book | Yes | 6 |
| Book | `30058` (`NAME(-30058)`) | Book | Book | Yes | 1 |
| Book | `30059` (`NAME(-30059)`) | Book | Book | Yes | 1 |
| Book | `30060` (`NAME(-30060)`) | Book | Book | Yes | 7 |
| Book | `30064` (`NAME(-30064)`) | Book | Book | Yes | 1 |
| Book | `30065` (`NAME(-30065)`) | Book | Book | Yes | 13 |
| Book | `30066` (`NAME(-30066)`) | Book | Book | Yes | 3 |
| Scroll | `2961` (`NAME(-2961)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `30027` (`NAME(-30027)`) | Scroll | Scroll | Yes | 1 |
| Scroll | `30028` (`NAME(-30028)`) | Scroll | Scroll | Yes | 24 |
| Scroll | `30035` (`NAME(-30035)`) | Scroll | Scroll | Yes | 3 |
| Scroll | `30039` (`NAME(-30039)`) | Scroll | Scroll | Yes | 1 |
| Scroll | `30062` (`NAME(-30062)`) | Scroll | Scroll | Yes | 3 |

## Books

### Book — object `3008`

- **Proposed UI name:** Tome of shifting lore
- **Alternatives:** Matthias's room tome; Living lore tome
- **Identification:** A magical, variable-content tome found in Matthias's room, with lore entries, quest clues, and hazardous effects.
- **Basis:** The FAQ places a random-effect tome in Matthias's room and lists entries about the Lord Warrior, Matthias, and El, matching these pages. No extracted page supplies a title or establishes Matthias as the owner, so the name is inferred from the tome's behavior and contents.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:184`. Script references use `NAME(-3008)`.

The game selects these passages conditionally and at random. They are listed in source order; each entry is one in-game reading page.

#### Page 1

{reader} turns the pages of the tome until {he/she} comes to one where the writing appears on a page as {he/she} is reading it.

...prepared for the Lord Warrior's visit. He will be inspecting the garden and other projects in the ziggurat. Also, be sure a map of the traps is drawn for him. You do not want to lose your head because of an oversight...

#### Page 2

{reader} turns the pages of the tome until {he/she} comes to one which is a personal entry by Matthias.

Romila has been pushing for Divulgence ever since Kalak was killed, and for once I am at a loss over what to do. I do not want to alienate her -- she is all too valuable a member of the Veil -- but Divulgence! I cannot see anything but harm coming from that pursuit. Some days, I just feel old.

#### Page 3

{reader} turns the pages of the tome until {he/she} comes to one that {he/she} can read.

Cults have begun springing up which worship El, the infamous defiler who even templars deem 'unsavory.' There seems no rhyme or reason to this cult, though evil never can explain itself. The cult seems most prevalent in the forests beyond Tyr, and travellers should beware.

#### Page 4

{reader} turns the pages of the tome until {he/she} comes to one that fills {his/her} vision to where {he/she} can see nothing else.

The Ringing Mountains are, aside from the Sea of Silt, the most dominant feature of Athasian geography, and also the home of many of Athas' most intriguing legends.
One such myth concerns Promere, a blacksmith so gifted it was said he could shape ordinary iron into weapons of finer quality than meteor metal produces. The source of his greatness was the mighty hammer he weilded, and many a poor soul has disappeared in search of it.

#### Page 5

{reader} turns the pages of the tome until {he/she} comes to one which describes the Cup of Life.

...a treasured object sought by many, it is reputed to have healing powers beyond any other. Even so, it is limited and must refill itself after use -- a process which can only occur under special conditions...

#### Page 6

{reader} turns the pages of the tome until {he/she} comes to one that is filled with musical notes.

The lyre music calls to {reader} like the distant crying of a child; and soon, a whispering voice issues from the tome with the words, 'In the clouds above the dusty sea, the Lyre of the Winds blows a plaintive air.'

#### Page 7

{reader} turns the pages of the tome until {he/she} comes to one that emits a faint glow.

It is speculated in some circles that Athas was not always the wasteland it is today, but that forests once stretched across the continents, separated by unimaginably large bodies of water. It is impossible to say if this is truth or not, for so little survives long on Athas and that is certainly true of its history.
Was it the appearance of the sorcerer-kings which plunged Athas into chaos? We may never know, though some writings have mentioned a great fire storm which swept over the whole of Athas.
The fire, said to be the anger of an elemental fire prince, was quelled only after a hero imprisoned it in a gem called the Fire Ruby.

#### Page 8

{reader} turns the pages of the tome until {he/she} comes to one with a drawing of a curious statue: four figures are gathered around a jar in a guarded posture, as if waiting for something to emerge.

#### Page 9

The only text reads, 'We are one in the Temple of the Cosmos.'

#### Page 10

{reader} turns the pages of the tome until {he/she} comes to one with the face of a horrific beast staring back at {him/her}. Its eyes glow with ferocious hatred and its grim mouth opens with a heart-stopping roar.

### Book — object `3121`

- **Proposed UI name:** Talo's recipe book
- **Alternatives:** Groza-root cookbook; Verini cookbook
- **Identification:** The cookbook consulted during Talo's recipe quest in the Volcano Temple.
- **Basis:** The FAQ places a blue book in Talo's room and directs the party to consult it before collecting groza root; page 2 names that ingredient. The association with Talo comes from quest context rather than a byline.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:217`. Script references use `NAME(-3121)`.

The two pages are alternate quest-state results, listed in source order.

#### Page 1

The book is filled with hundreds of recipes. You flip through a couple of them, but once you see some of the required ingredients, you promptly close the book.

#### Page 2

You turn to page 37.

...key ingredients in this dish is the elusive groza root. Any cook worth his weight has an ample supply of these shy roots on hand at all times. The dish cannot be properly prepared without...

### Book — object `3213`

- **Proposed UI name:** Solurnis's spellbook
- **Alternatives:** Solurnis's journal; El summoning notes
- **Identification:** Solurnis's personal spellbook and journal concerning his plan to summon and control El.
- **Basis:** Page 1 explicitly calls it “Solurnis's spellbook.” The FAQ identifies the odd book on Solurnis's body as his journal and describes the spells obtainable from it.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:241`. Script references use `NAME(-3213)`.

#### Page 1

Solurnis's spellbook.

I know El has designs on my life, too. I will trick him though. I will be his summoner and controller.

#### Page 2

Through him I will defeat Tantris and Jestris and lead all the yuan-ti to my personal glory!

#### Page 3

I fear, though, that any major battle nearby may trigger his return, in this case he will be uncontrolled.

#### Page 4

El seems to feel that he can free himself only by possessing his old artifacts -- El's Drinker and El's Armor.

### Red book — object `30032`

- **Proposed UI name:** Devotion to King Kalak
- **Alternatives:** Kalak loyalist tract; Kalak's ascension
- **Identification:** An anonymous pro-Kalak tract that praises his rule and ziggurat, then records a hidden-door clue.
- **Basis:** The extracted text explicitly concerns Kalak but names no writer. The FAQ places a large red book in the Volcano Temple's north wing; the proposed name is inferred from the document's subject, not from supported authorship.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:161`. Script references use `NAME(-30032)`.

#### Page 1

{reader} flips to a page which catches {his/her} eye.

My entire life is devoted to our proud and magnificent king, and it is a life well spent. King Kalak is the embodiment of what Athas requires: a strong, direct ruler who brooks no half-measures in his subjects. After 1,000 years of efficient rule, one cannot argue with his success. I count myself privileged to serve him for my short lifetime -- as should everyone from the basest slave to the richest noble.
Yet, Kalak's greatness does not end with his strength. His wisdom is boundless, as could be seen in the construction of the ziggurat. If his detractors would look beyond the immediate hardships it causes, they would realize King Kalak is

#### Page 2

using the ziggurat to transform himself into the mightiest king on Athas. Soon, all will kneel before my magnificent patron.

#### Page 3

On the back page, {reader} notices what at first seems a water stain, but is actually a depiction of the statue of Kalak in front of the pyramid. Above the statue is a medallion with a curious design, and below it is a staircase.

Scribbled on one of the pages are the words: 'Two knocks and a rap to open the door.'

### Book — object `30036`

- **Proposed UI name:** Tarrasque conquest journal
- **Alternatives:** Lord Warrior's journal; Kaisharga war journal
- **Identification:** A first-person campaign journal by the undead plotter who intends to awaken the tarrasque, conquer Tyr, and overthrow the Dragon.
- **Basis:** Wikipedia identifies the Dragon and Lord Warrior as the planners of Tyr's conquest, and the FAQ shows the Lord Warrior awakening the tarrasque. The entries fit that role closely, but the writer never names himself, so attribution to the Lord Warrior remains contextual inference.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:6`. Script references use `NAME(-30036)`.

#### Page 1

This foray into Tyr is the perfect chance for me to gain my freedom from the dragon, and he thinking that I do this for him! I spit on his scaly hide! After years of indignity under his vengeful rule, I will at last be able to assert my own power and reign supreme as I should have in Ur Draxa. When the dragon gave me the 'gift' of undeath to prevent me from becoming his rival, he should have realized how powerful I am! My mind is far superior to his worm-eaten brain.

#### Page 2

The fools gave me a perfect excuse when they attacked the pyramid. I no longer need to pretend I am doing the dragon's bidding, and can concentrate on discovering a way to awaken the tarrasque. I am but days away from the answer, and then I shall begin my conquest of this stinking little city -- a mere prelude to crushing Ur Draxa! And I will see fear in the dragon's cold eye! I must devise a way to keep the dragon on the brink of death for as long as possible, perhaps forever -- seeing him quaking in fear whenever I draw near -- how I would relish such diversions!

#### Page 3

These adventurers have grown annoying! They thwarted my efforts to take the Fire Ruby! I should have gone myself instead of sending that simpering templar -- curse his worthless neck, I do hope he suffered for his incompetence! It doesn't matter, though. It kept the templars from being too inquisitive about my true purpose -- and when I summon the tarrasque, all on Athas will cower on their knees before me!

### Brown book — object `30038`

- **Proposed UI name:** Smid's private journal
- **Alternatives:** Smid's betrayal journal; Draxan conspiracy journal
- **Identification:** The private journal of Smid, the Draxan high templar, recording plans to deceive and later destroy the Tyrian templars.
- **Basis:** The document's framing explicitly names Smid and identifies it as his private journal. The FAQ's cupboard journal near Oberhan's evidence is consistent with this item, but the name does not depend on that placement.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:302`. Script references use `NAME(-30038)`.

#### Page 1

The private journal of the Draxan high templar, Smid.

Most of the journal is boring administrative detail.

But on one page you find evidence that the Draxans intended to betray the trust of the Tyrian templars.

Our spy confirms the templars of Kalak are pretentious buffoons, unsuited to worship at the feet of the Dragon. Therefore will I deceive these Tyrians into believing the Dragon will be their patron, and use them to help the Lord Warrior with his preparations. When their usefulness is past, they will all be put to the flame. Now the Lord Warrior sends our spy out to the hinterlands, to visit a tribe of jann. What the purpose may be, I do not know.

### Book — object `30043`

- **Proposed UI name:** Prince of Pagnasta
- **Alternatives:** Trogari's travel satire; Tavara's quest letters
- **Identification:** A work explicitly titled *Prince of Pagnasta* and credited to Trogari, presented as comic letters from the adventurer Tavara.
- **Basis:** The title and byline are printed on page 1. The later signature names Tavara, but the text does not explain whether Tavara is the narrator, a character, or another contributor.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:190`. Script references use `NAME(-30043)`.

#### Page 1

Prince of Pagnasta, By Trogari

My darling, please forgive me for my obsession. I have sought the ultimate for so long now that I can no longer tell one adventure from another, and time has little meaning.

Long have I sought the ultimate, and it has been a hard journey indeed. An unseen force seems to hinder me night and day. Sometimes this force has gone so far as to slow time itself so the world moves in slow motion!

#### Page 2

On my last quest, this malicious spirit even stole some of my hard-earned items from my very hands! Never again did I see these items, and many paths were blocked because of the loss.

Recently, I found myself in a new land! I must admit it was refreshing after the seeming eternity I spent in that alternate plane I often found myself. I was almost at my wits' end with that place.

#### Page 3

The citizenry of this new land seemed to be under a spell. They were very brief with me and offered almost no information as to what needed to be done. Many times their questions seemed more like statements.

Even those that knew something seemed misinformed. One fellow asked that I visit Morgrath's tomb -- I looked for days and days for such a place, but I could never find it, nor did the fellow say any more about it.

#### Page 4

I became obsessed with exercise, and began to run and jump everywhere I went. I could write books on the amount of jumping I did, but I do not wish to bore anyone. Looking back on it, it was more tedium than excitement.

Amidst all this running and jumping, I somehow saved this land! Had I blinked, I fear I would never have known! I swear this was the shortest quest I have ever undertaken. Even now I don't clearly know what I saved them from.

#### Page 5

I would like to tell you, my love, that I will be home soon, but I fear that there is more in store for me before I am through. I am beginning to despise this foolish quest. The ultimate has become drearier with every outing.

Give my love to the children, and remind them of me from time to time.

All of my love. Tavara

#### Page 6

My dear, I found this amusing and perhaps you will as well. It turns out that there is no Morgrath's tomb! Although this fool would speak of nothing else, it did not exist!

Was he just a fool, or was this more of the spirit's doing? In any respect, I believe this world to be full of such inconsistencies. I am surprised those that rule did not see them and have them removed.

### Book — object `30058`

- **Proposed UI name:** Watchers activation fragment
- **Alternatives:** The stolen keys; Temple emergency fragment
- **Identification:** A damaged record about the Dragon's arrival, a traitor, stolen keys, and the activation of “watchers.”
- **Basis:** The FAQ confirms that several journals are scattered around the Sorrows, but it does not identify this fragment or its placement. The surviving text names no writer, exact site, or intended reader, so this is a content-only inferred name.
- **Confidence:** Low

Source: `GPLDATA.GFF / GPL:324`. Script references use `NAME(-30058)`.

#### Page 1

There is very little left of this book. Only a fragment of text remains on one of the surviving pages.

...agon has come! Our... ...traitor... ...stolen the keys...

...no choice... ...activate the watchers...

...all will be destroyed. May... ...protect the...

### Book — object `30059`

- **Proposed UI name:** Xavier and the watchers
- **Alternatives:** Watcher control mishap; Xavier's close call
- **Identification:** A damaged anecdotal record of Xavier nearly being attacked after attempting to control the watchers without the required items.
- **Basis:** Xavier, Kelvar, the watchers, and the control items are explicit in the fragment. The FAQ provides only the broader context of scattered journals in the Sorrows, so the proposed name is inferred solely from the surviving content.
- **Confidence:** Low

Source: `GPLDATA.GFF / GPL:325`. Script references use `NAME(-30059)`.

#### Page 1

...ide note, I must rec... ...this event, that although funny, could...
...angerous to anyone who attempted to control the g...

...eems Xavier was not told about needing the control items...
...when the watchers spoke...

...should have seen the look on his face! Luckily, Kelvar was ne...
...sed the control items to stop the watchers. Xavier would have...
...to pieces. ...awful mess to clean up.

### Book — object `30060`

- **Proposed UI name:** Bloodletter temple letter
- **Alternatives:** Jorvin and Bloodletter; The Bloodletter fiasco
- **Identification:** An anonymous personal letter from a temple-order member recounting Jorvin's repeated, disastrous use of Bloodletter.
- **Basis:** Bloodletter, Jorvin, the order, and the temple incident are explicit, while the sender and recipient are not named. The FAQ notes a nearby journal about Bloodletter in the Sorrows, but it does not link that placement to an object ID.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:325`. Script references use `NAME(-30060)`.

#### Page 1

My dear, you have no doubt heard the stories of the legendary Bloodletter sword that is kept in this temple. I have heard many rumors as to its purpose and power, but none of them are close to the truth.
As a new member of the order, I was naive. I could talk of nothing but bloodletter, and I could not understand the other monks when they groaned at its mention. Now, however, my eyes are open, and the myth of this order has been dispelled.

#### Page 2

Although sworn to secrecy, I cannot resist sending you this description of what took place in the temple yesterday. Please do not tell anyone, or I would be thrown out of the order.

This sword is apparently a curse as well as a blessing. I only hope that Jorvin will be ready to fight again before the Dragon comes.
Bloodletter clutched in hand, Jorvin strode into the temple proper. All the priests made way for the warrior, who staggered down the aisle, staining the carpet with the blood that flowed from his many wounds.

#### Page 3

Brother Manard looked at the bloodstained rug and sighed. 'Do you know how long it took me to clean that rug last time?' he complained. He was quickly silenced for fear that Jorvin would hear.

With as much pomp and circumstance as a semi-conscious warrior could muster, Jorvin approached the altar and placed Bloodletter into the hands of the watchers. Before even the watchers could respond, he collapsed in a heap.

#### Page 4

'Do we REALLY have to heal him again?' Brother Lanat remarked. 'I'm getting tired of this. We've got better things to do.'

'And how many times am I going to clean this rug? This is the third time this week!' Brother Manard quipped.
Father Malignus silenced all the chatter. He looked to the watchers and bade them to put Bloodletter into its tomb. It was done. The sword was safely away from the touch of any mortal.

#### Page 5

'We've got to get rid of that thing.' Father Malignus remarked, gesturing toward Bloodletter's tomb. 'Every time Jorvin gets Bloodletter in his hand, he goes running off to defend the temple.' Malignus closed his eyes as if trying to remember something.
'What were we being 'threatened' by this time?' he asked.
'I believe it was hej-kin this time... or was it sewer rats? I can't remember.' Acolyte Forin remarked.
'No, rats were LAST week. This week it was spiders -- I'm sure of it.' another acolyte added.

#### Page 6

'Giant spiders?' Father Malignus asked, wincing in preparation of the answer he knew was forthcoming.
'Well, no. Regular spiders actually, but there were at least... four or five of them.'
'How on Athas could someone get so bloody fighting spiders? He could have just stepped on them!' Father Malignus threw his hands up in exasperation, and let out a great sigh. 'Well, let's heal him and get it over with.

#### Page 7

Brother Manard moved over to Jorvin's prone form and examined him.
'Uh... Father Malignus? Jorvin's dead again.'
'Oh, this is just GREAT.' Malignus put his hands on his hips and looked about the room at the gathered monks. Most of them were admiring the ceiling.
'All right, who's going to resurrect him THIS time?'

### Book — object `30064`

- **Proposed UI name:** Sorval's final notes
- **Alternatives:** Sorval's beast notes; Notes on the statues
- **Identification:** The last surviving entry in Sorval's notes about the statues' mechanical housings and the beast's eyes.
- **Basis:** The framing explicitly identifies the material as Sorval's notes and calls this the last entry. The FAQ corroborates Sorval's statue research and murder in the Volcano Temple.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:191`. Script references use `NAME(-30064)`.

#### Page 1

This book contains some of Sorval's notes. {reader} reads over the last entry in the book.

... to the purpose of these, I can only begin to imagine. There are simple mechanical housings in all of them, and were I to carve one open, I would not be surprised to find it hollow.

Could this have perhaps been some kind of fountain? Was this volcano ever filled with water instead? If they could be restored, there might be some significance found among their actions.

I have become most fascinated with the beast. The most complex and unique of all of them, there is a way to access its inner workings, and I'm certain it has something to do with the eyes....

### Book — object `30065`

- **Proposed UI name:** Sorval's statue research
- **Alternatives:** Study of the temple statues; Verini automaton research
- **Identification:** Sorval's extended research record on the temple's mechanical statues, their water-driven workings, and the disaster they may depict.
- **Basis:** The framing explicitly identifies Sorval's handwriting and research. The FAQ directs the party to read a green book's section on the Beast during the Volcano Temple investigation, but the exact physical-book match is not established by object ID.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:191`. Script references use `NAME(-30065)`.

#### Page 1

This book is written in Sorval's flowing script. It outlines his research on the statues and their workings.

The interior of the musician, from my tests, is hollow, with most of the space taken up by large chambers and very few gears. There is a hole for air in the back of it and what looks to be a pump within.

Could it be that the musician used water to pump in air and divert it through the chambers to make music? I see no other answer. This must truly have been a spectacular creation.

#### Page 2

Unfortunately, the musician fared badly from the magma, and many of the lower chambers are half-filled with solid rock, so I cannot go any further with it.

#### Page 3

As to what this represented, I believe it was peace, or healing. The figure is clearly connected with nature, as is observed from the branch it carries and the laurel around its brow.

As to its workings, this statue had the least amount of movement -- only the head and arms are jointed. I cannot begin to even guess at its role in the play.

#### Page 4

The beast is indeed the central one of all of them. I feel that it must represent fear, or some other idea that its creators felt embodied something terrible and feared.

All of the other statues look as if they are made to react to the beast. Whoever designed them was indeed a genius -- not only artistically, but mechanically. Sketches of its researched workings are in my journal.

#### Page 5

A complex series of gears driven by water must have run the entire... play. This device must have told a story of some kind -- I cannot determine its specifics.

My journal contains more theories and sketches. It is unfortunate the magma restricts my research so. It has filled up parts of some of the statues, making them inoperable.

#### Page 6

I will transfer my journal entries here when I complete more research. Since the binding on my journal was destroyed, I re-bound it with the cover of the old mineral analysis book that was rotting away.

#### Page 7

The frightened one is the best name I can come up with for it, for that is what it depicts. A cowering figure with arms raised to his face. Apparently, this was to represent the creators.

I say this because he cowers before the beast, and is not looked at by all the others in the circle. This would suggest that the statue is afraid of something that is looming over him, out of his control.

#### Page 8

His mechanics are quite complex, for he kneels and also uses his arms. Water pressure must have been used to stand him, and then he would cower then the water was let out of the chambers.

Apparently, there was something that the creators knew was coming, but did not or could not stop. I believe solving the puzzle of these statues could lead me to learn just what happened to Athas.

#### Page 9

The most mysterious of all the statues, this one is completely inaccessible to me because it is almost completely filled with magma. I cannot open its cloak, nor do I want to try for fear of breaking it.

Perhaps this was the representation of the unseen force that drove the beast to destroy. Whatever it was, it is indeed sinister, and I feel unclean even touching it.

#### Page 10

Why this statue was included with such an otherwise morose ensemble is beyond me. There is nothing that would suggest its purpose, other than it seems completely oblivious to its surroundings.

But perhaps that is just the point -- that most of the people were oblivious to the oncoming beast, and so were consumed when it came upon them.

#### Page 11

Mechanically, this statue is a treat, for its arms appear to have actually tossed objects back and forth, in a mimicry of juggling. Whatever it juggled is long gone, but it must have been a ball of some kind.

The science involved in making the fool juggle is astounding -- perfectly predicting the object's path from one hand to another is indeed a great feat.

#### Page 12

I must conclude from these statues that whoever created them and this temple knew more than all of our great preservers and priests will ever know.

The number of inventions that are possible after investigating these statues is indeed incredible -- I cannot wait to share this knowledge with my fellow verini and all of Athas.

#### Page 13

However, I am far from finished with my research, and I believe that I will be occupied with these statues until the day I die. Hopefully by then, I will have answers to many of my questions.

### Book — object `30066`

- **Proposed UI name:** Sorval's warning
- **Alternatives:** Galinix conspiracy warning; Sorval's final journal entry
- **Identification:** Sorval's hidden warning that Galinix threatened him and might kill Nortemus, seize the seal, and trigger an eruption.
- **Basis:** The framing dates the entry before Sorval's death, and the text says it was hidden in case he died. The FAQ independently identifies Sorval's murder and the evidence used against Galinix in the Volcano Temple quest.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:191`. Script references use `NAME(-30066)`.

#### Page 1

This journal entry is dated two days before Sorval's death.

I could not believe it when I went to talk to Galinix, and found him mixing potions and chemicals in the meditation chamber! He immediately became angry and threatened me!

Galinix has always been second in everything, and I think that he wants to be in charge so badly that he would kill even Nortemus to get it. I fear for Nortemus, but doubt he will believe me.

#### Page 2

I will confront Galinix and try to talk him out of this. Already I begin to fear for myself, as I doubt Galinix can trust me not to tell Nortemus. I will hide this entry in hopes that someone finds it.

That is, if I die, which seems very likely at this point. Galinix must be stopped before he can kill Nortemus -- Galinix does not have the knowledge to control the seal!

#### Page 3

Were he to become keeper, the volcano would surely erupt, and all of us would be killed in his foolish quest for power.

## Scrolls

### Scroll — object `30027`

- **Proposed UI name:** Orders for Bakula
- **Alternatives:** Bakula's mission orders; Matthias's instructions
- **Identification:** A signed mission letter from Matthias to Bakula concerning a contact, the Veiled Alliance headquarters, Arslan, and a templar rumor.
- **Basis:** The salutation explicitly names Bakula and the signature explicitly names Matthias. The FAQ confirms Arslan's role in leading the party to the Veiled Alliance headquarters.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:26`. Script references use `NAME(-30027)`.

#### Page 1

Bakula,

You are to meet our contact at the caravan gate and go immediately to the Veiled Alliance headquarters. Arslan can help you in this. Before meeting the contact, though, I want you to check out that rumor about the templars. It is no doubt just another ghost story, but now is not the time to be careless.

Matthias

### Scroll — object `30028`

- **Proposed UI name:** Tyrian minecart directions
- **Alternatives:** Minecart route guide; Mine rail directions
- **Identification:** A route guide for the Tyrian Mines' second-level rail network, with destination-specific minecart directions.
- **Basis:** The scroll labels each route and names the same railheads and settlements described throughout the FAQ's Tyrian Mines Level 2 walkthrough. No author or issuing organization is identified, so the name is content-based.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:289`. Script references use `NAME(-30028)`.

The script selects a route by reader code. Route variants are listed in source order, with each `GSTR[2]` boundary preserved as a page break.

#### Page 1

The scroll reads, 'directions to Black Furrow.' Continue reading?

Take the ore car back to Hadro's Half Acre. Set the switch to 'up' and board the ore car again.

#### Page 2

Now the ore car will take you to Spiderleg. Set this switch also to 'up' and board the ore car again. It will take you to Black Furrow.

#### Page 3

The scroll reads, 'directions to The Gaunt.' Continue reading?

Take the ore car back to Hadro's Half Acre. Set the switch to 'up' and board the ore car again to go to Spiderleg.

#### Page 4

Hike from the north railhead of Spiderleg to the south one. Set this switch to 'down' and board the ore car. It will take you to The Gaunt.

#### Page 5

The scroll reads, 'directions to Hourglass.' Continue reading?

Take the ore car back to Hadro's Half Acre. Flip the switch up and board the ore car again to go to Spiderleg.

#### Page 6

Hike from the north railhead of Spiderleg to the south one. Set this switch to 'up' and board the ore car. It will take you to Hourglass.

#### Page 7

The scroll reads, 'This is how to get to the Luckout Tunnels.' Continue reading?

Take the ore car back to Hadro's Half Acre, and hike across it to the western railhead.

#### Page 8

Set the railhead switch here to 'down' and board the ore car. It will take you to the Luckout Tunnels.

#### Page 9

The scroll reads, 'How to find the Old Digs.' Continue reading?

Take the ore car back to Hadro's Half Acre, and hike across it to the western railhead.

#### Page 10

Set the railhead switch here to 'down' and board the ore car. It will take you to the Luckout Tunnels.

#### Page 11

In the Luckout Tunnels, set the railhead switch to 'down' and board the ore car. It will take you to the Old Digs.

#### Page 12

The scroll reads, 'How to find Rattlenook, where the Mushroom Woman lives.' Continue reading?

Take the ore car back to Hadro's Half Acre. Set the switch to 'up' and board the ore car again for Spiderleg.

#### Page 13

In Spiderleg, set the switch here to 'up' and board the ore car again. It will take you to Black Furrow.

#### Page 14

In Black Furrow, hike to the northern railhead and call for an ore car. It will take you to Rattlenook.

#### Page 15

The scroll reads, 'This is how to reach the mines at Redrock.' Continue reading?

Take the ore car back to Hadro's Half Acre, and hike across it to the western railhead.

#### Page 16

Set the railhead switch here to 'up' and board the ore car. It will take you to the Redrock mines.

#### Page 17

The scroll reads, 'How to get to Spiderleg.' Continue reading?

Take the ore car back to Hadro's Half Acre. Set the switch to 'up' and board the ore car again for Spiderleg. Good luck.

#### Page 18

The scroll reads, 'This is how to reach the Stumbledowns.' Continue reading?

Take the ore car back to Hadro's Half Acre. Set the railhead switch here to 'up' and board the ore car. It will take you to Spiderleg.

#### Page 19

In Spiderleg, set the switch at the northern railhead to 'up'. Now this ore car will take you to Black Furrow.

#### Page 20

In Black Furrow, hike to the northern railhead, and ride the rails to Rattlenook.

#### Page 21

In Rattlenook, set the switch at the railhead to 'down'. Now this ore car will take you to Hourglass.

#### Page 22

In Hourglass, set the switch at the railhead to 'down'. Now this ore car will take you to the southern part of Spiderleg.

#### Page 23

In Spiderleg, set the switch at the southern railhead to 'down'. Now this ore car will take you to The Gaunt.

#### Page 24

In The Gaunt, set the railhead switch to 'up'. Now you can ride this rail to Stumbledowns.

### Scroll — object `30035`

- **Proposed UI name:** Tarrasque awakening journal
- **Alternatives:** Urn of Utatci journal; Lord Warrior's ritual notes
- **Identification:** Three first-person entries by the planner who stole the Urn of Utatci and prepared the Temple of the Cosmos to awaken the tarrasque.
- **Basis:** The FAQ shows the Lord Warrior carrying out this ritual, while Wikipedia identifies him as the Dragon's general and an antagonist of the Veiled Alliance. The document is unsigned, so authorship by the Lord Warrior is a strong contextual inference rather than explicit provenance.
- **Confidence:** Medium

Source: `GPLDATA.GFF / GPL:6`. Script references use `NAME(-30035)`.

#### Page 1

My raid on the Veiled Alliance has proven more profitable than I had hoped. Not only did I recover the Urn of Utatci, but certain texts as well. It is clear from them that I must return the urn to the Temple of the Cosmos where the tarrasque was defeated in order to awaken the monster. It will be a simple matter for my great intellect to devise a portal to take me there. All that is required is a confluence of all four elements to be balanced, easily achieved with runes made from their corresponding elements.

#### Page 2

The Temple of the Cosmos was pitifully guarded and did not require the force I took through the portal. However, the wards on the Urn of Utatci grew more powerful when I placed it on the altar -- something to do with the statues there. It is an unanticipated problem, but one which will fall to my superior mind with little effort. I sense the statues -- wards themselves -- are weak, lacking their magical treasures. It is a weakness I can take advantage of.

#### Page 3

Nothing is beyond my grasp! I have mastered the gates to the Temple of the Cosmos and can now seal it while I am performing the rituals for awakening the tarrasque. They also provide a convenient source of elemental energy for the awakening itself -- I almost regret not having the need to hunt down those adventurers for the relics they are gathering. Their screams of pain as I toyed with their lives would have been quite amusing.

### Scroll — object `30039`

- **Proposed UI name:** Smid's priorities
- **Alternatives:** Draxan priorities; Smid's task list
- **Identification:** Smid's ordered list of Draxan objectives involving the jann, the Veiled Alliance, and the Dragon's arrival.
- **Basis:** The framing explicitly identifies Smid and gives the scroll's title as “Priorities.” The primary name preserves both supported details without inferring an author beyond the supplied attribution.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:302`. Script references use `NAME(-30039)`.

#### Page 1

A scroll of the Draxan high templar, Smid, entitled 'Priorities.'

First, the Lord Warrior's business with the jann.

Second, using the Tyrian templars to neutralize the Veiled Alliance.

Thirdly, preparing the place of Welcome Arrival for the Dragon of Ur Draxa.

### Scroll — object `30062`

- **Proposed UI name:** Orders to seize the Fire Ruby
- **Alternatives:** Fire Ruby orders; Volcanic-temple orders
- **Identification:** Orders issued under the Lord Warrior's authority directing Draxan agents to take the Fire Ruby from the verini's volcanic temple.
- **Basis:** The issuing authority, objective, agents, and destination are explicit in the text. The FAQ also reports a readable scroll on a slain Templar outside the Volcano Temple, but it does not identify that item by object ID.
- **Confidence:** High

Source: `GPLDATA.GFF / GPL:191`. Script references use `NAME(-30062)`.

#### Page 1

The scroll contains orders for, assumably, the Draxans.

#### Page 2

By orders of the Lord Warrior, you are to travel to the ringing mountains in search of the Verini's volcanic temple. There you will find the Fire Ruby -- obtain it at all costs!

#### Page 3

We cannot allow the ruby to fall into the hands of those that would rebuild the veiled alliance. Let nothing stand in your way.
