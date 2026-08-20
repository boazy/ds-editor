# Dark Sun: Shattered Lands books and scrolls

This catalogue records the installed game's book and scroll object definitions. It transcribes each readable document page together with page-specific framing printed as part of that reading branch. General inventory prompts, failure messages, and unrelated actions elsewhere in the same handler are excluded. Object IDs are shown as positive editor resource IDs; GPL scripts encode the same objects as negative `NAME(...)` values.

The installed Shattered Lands data has no definition whose stored label is exactly `Book`. It has 24 definitions named exactly `Scroll`; four have readable inventory handlers. Three named books are also readable and are included after the generic-object inventory.

Catalogue entries follow the scripts' document order. When a handler prints framing panels before a document page, those panels are folded into the following catalogue entry; `GSTR[2]`, `GSTR[3]`, and `BOOK` therefore identify source transitions but do not always become separate catalogue entries. Dynamic character names are represented as `{reader}`.

No transcribed document page or included framing is shortened or summarized. Mid-sentence page endings continue under the next page heading. Ellipses and paired hyphens at the end of a document are part of the installed game script; the catalogue does not omit a continuation.

## Generic object inventory

| Category | Object ID | Stored label | Editor label | Inventory-readable | Extracted pages |
|---|---:|---|---|:---:|---:|
| Scroll | `1092` (`NAME(-1092)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1400` (`NAME(-1400)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1401` (`NAME(-1401)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1402` (`NAME(-1402)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1403` (`NAME(-1403)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1404` (`NAME(-1404)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1405` (`NAME(-1405)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1406` (`NAME(-1406)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1407` (`NAME(-1407)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1408` (`NAME(-1408)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1409` (`NAME(-1409)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1410` (`NAME(-1410)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1411` (`NAME(-1411)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1412` (`NAME(-1412)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1413` (`NAME(-1413)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1414` (`NAME(-1414)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1415` (`NAME(-1415)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1416` (`NAME(-1416)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `1418` (`NAME(-1418)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `2045` (`NAME(-2045)`) | Scroll | Scroll | No use handler/text located | 0 |
| Scroll | `30055` (`NAME(-30055)`) | Scroll | Scroll | Yes | 5 |
| Scroll | `30115` (`NAME(-30115)`) | Scroll | Scroll | Yes | 3 |
| Scroll | `30116` (`NAME(-30116)`) | Scroll | Scroll | Yes | 6 |
| Scroll | `30117` (`NAME(-30117)`) | Scroll | Scroll | Yes | 2 |

## Named readable books

| Object ID | Stored label | Pages |
|---:|---|---:|
| `30046` | Keldar's Book | 1 |
| `30048` | Book of Focuses | 4 |
| `30051` | Book of Guidance | 2 |

## Books

### Keldar's Book — object `30046`

**Proposed UI name:** Keldar's death ledger
**Alternatives:** Keldar's victim list; Crossed-out names
**Identification:** The stored label and FAQ placement support Keldar's ownership. Its use as a death ledger is inferred from the crossed-out names and Keldar's dialogue about recording how people wish to die.
**Basis:** The first FAQ places the book on Keldar after the fight and describes his morbid writing habit. The second FAQ confirms the Keldar encounters but does not identify the book.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:52`. Script references use `NAME(-30046)`.

#### Page 1

Most of the pages contain an endless list of names, scrawled haphazardly in no order that you can perceive. The final journal entries are the only ones that catch your eye.

{reader}
You notice that your names have been crossed out. Following that, there is only one other name, or, rather part of one.

Keld....

### Book of Focuses — object `30048`

Does not need disambiguation.
**Alternatives:** Power focus treatise; Book of Focuses; Defiler focus research
**Identification:** An anonymous technical discussion of disguised power focuses and the protections they can grant defilers.
**Basis:** The subject is explicit in the extracted text. The FAQs describe books in Balkazar's school as clues to defeating him by destroying his mirror focus, but neither FAQ identifies this book's author or earlier provenance.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:81`. Script references use `NAME(-30048)`.

#### Page 1

Opening this book, you see that it is concerned with the creation, use of, and destruction of power focuses. You flip to a passage in the book and begin reading....

#### Page 2

...have shown that focuses have classically been amulets or staves that are invoked to grant favors. However, with more materials becoming available, the design of focuses is changing rapidly.

One great step in the evolution of focuses has been the use of common objects that one would expect to find in any house on Athas. This way, it is not obvious from where the wizard's power comes.

I have even heard tales of furniture being used as focuses, but it is unlikely. How could a piece of furniture possess the polished surfaces that are required of a focus? Speculations abound. One object with....

#### Page 3

The author begins to get into specifics, so you skip ahead.

#### Page 4

...focuses have been known to grant their keepers powers from the darker planes. Numerous fireside tales have been spun about the defilers that could not be killed as long as their focus was intact.

Interestingly enough, I have discovered proof that there may be focuses powerful enough to grant just such powers -- be it in the form of incredible regenerative powers, a magical aura that protects the defiler from harm, or immortality itself.

Were a defiler able to combine these abilities with those of hiding the focus within a common object, the results would be difficult to contain, at the least.

I recall a certain defiler by the name Scrimshander tha--

### Book of Guidance — object `30051`

Does not need disambiguation.
**Alternatives:** Nilragor's path cipher, Teleporter route; Book of Guidance
**Identification:** Nilragor's signed directional cipher for the Wyrm School teleporter maze. The first letters yield `E-S-N-W-E-N-N`.
**Basis:** The signature and acrostic appear in the extracted text. The second FAQ explicitly gives the same sequence as the teleporter-maze solution.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:81`. Script references use `NAME(-30051)`.

#### Page 1

All of the pages in this book have been crossed out, save one. A single faded inscription is all that remains:

#### Page 2

When dealing with direction:

Every Search, Not Warranted, Earns Naught. -- Nilragor

## Scrolls

### Scroll — object `30055`

**Proposed UI name:** Dagolar's apology
**Alternatives:** Letter to Dagolar's brother; Confession of fratricide
**Identification:** A signed apology from Dagolar to the brother he killed and left in an undead state.
**Basis:** The text names Dagolar as the writer and the addressee as his brother. Both FAQs connect the surrounding scrolls to Dagolar's undead brother, though they spell that brother's name differently.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:51`. Script references use `NAME(-30055)`.

#### Page 1

You unroll the moldy scroll and begin reading:

#### Page 2

My brother, please forgive me for what I have done to you. I know that you may not be able to understand this scroll, but I hope that you will be able to understand why I did this to you.

#### Page 3

I could not bring myself to bury you, nor could I forgive myself for killing you. I wanted to hear you tell me that I was forgiven, but now I find that I cannot muster the courage to face you.

#### Page 4

I wish that you could understand this, but I fear that you are a mindless creature now, driven by hunger and little else.

#### Page 5

My servants will tend to your needs, and I will see if I can summon the courage to face you -- in time.

Your brother, Dagolar.

### Scroll — object `30115`

**Proposed UI name:** Brother's note on Dagolar
**Alternatives:** Staff of Parting note; Before Dagolar's tunnels
**Identification:** An unsigned note by Dagolar's brother, written before confronting him and explaining why the Staff of Parting was hidden.
**Basis:** The family relationship, intended confrontation, and hidden staff are explicit in the text. The FAQs connect the related scrolls to Dagolar's undead brother but disagree on the spelling of his name, so the primary name does not assign one.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:126`. Script references use `NAME(-30115)`.

#### Page 1

The scroll, written with a meticulous hand, is worm-eaten and the edges are frayed where rats have gnawed it. However, {reader} can still read much of it.

#### Page 2

I have found my brother's lair, fiendishly hidden beneath a pool of water. Soon, I will confront Dagolar with his evil and the abominations he creates. He cannot refuse his own brother!

#### Page 3

I fear I must hide the Staff of Parting before I enter Dagolar's tunnels. My brother is too likely to twist its magic, so I must trust in luck that no one finds it and follows me into Dagolar's lair.

### Scroll — object `30116`

**Proposed UI name:** Rajak's invasion warning
**Alternatives:** Warning from Draj; Messenger's warning
**Identification:** Rajak's warning to an unnamed village contact that Tectuktitlay's army is preparing to destroy the free villages.
**Basis:** The scroll is signed by Rajak and names Tectuktitlay, the threatened villages, and the Drajian army. Both FAQs identify it as the messenger's warning found on a body near Teaquetzl, but neither identifies the intended recipient.
**Confidence:** high

Source: `GPLDATA.GFF / GPL:107`. Script references use `NAME(-30116)`.

#### Page 1

It was urgent that you received this message, so I have taken a risk and excused myself from the company of the commanders to pen this.

#### Page 2

I have grave news. Tectuktitlay's armies are indeed massing, though not for some far away campaign -- they are massing against us!

#### Page 3

I have learned that soon now, the armies will march into the wastes to wipe our village and others like it from the face of Athas. We are in grave danger, and I felt that you must know immediately.

#### Page 4

I beg of you, take what you can and leave the village to the winds! It seems that the visionary's prophecy looks more like the ravings of a madman and less like the true gift for foresight. I see no band of 'heroes' that will come and save us from the might of Draj's army, nor can we rely on it any longer.

#### Page 5

I will send this message by my most trusted servant -- I pray he reaches you before the armies do.

#### Page 6

I will try and report to you again if I can, but I fear that I am already under suspicion, so this may well be the last you hear from me. May fortune protect us all.
Rajak

### Scroll — object `30117`

**Proposed UI name:** Plot against Dagolar
**Alternatives:** Staff theft plot; Sewer loyalist's note
**Identification:** An unsigned note by a Tectuktitlay loyalist who plans to take the ratmen's magical staff and expose Dagolar.
**Basis:** The plan and allegiance are explicit in the extracted text. The FAQs confirm that the Skull Elders guard the Staff of Parting and that Dagolar's lair lies beneath Draj, but they do not identify the writer.
**Confidence:** medium

Source: `GPLDATA.GFF / GPL:126`. Script references use `NAME(-30117)`.

#### Page 1

Most of the parchement is illegible. However, {reader} is able to make out a few lines through the stains and scrawled handwriting.

#### Page 2

Those filthy ratmen! I discovered their secret. A magical staff, which I will take from those disgusting skulls they worship. Then I can prove my worth to Tectuktitlay by exposing the blasphemer, Dagolar, who lurks beneath the very sewers of Draj. I will kill Dagolar myself for such an outrage!
