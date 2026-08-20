## For later

### Fixes

1. Readable items should not be included with the editor (I don't want to
   include any game data). They should be read from the game. Like other game
   data, we can cache it in the game asset cache.

### Spell UI

1. Add a search box on top with interactive search.
2. Add icons/sprites for each spell group
3. Make each spell group and sub-group (levels) collapsible

### Item UI

1. Different sizes for sprites. e.g. ring, some gems need to be scaled smaller
   based on the ratio of their original size to max item sprite size.
2. Improve slot background: Do not use our own slot background at all.
   Use equipment slot sprites when not equipment is equipped (like now) or the
   general background sprite that the game is using (for empty backpack slots or
   as background for any backpack/equipment slot with an item). The
   border/effects should operate on this background.
3. Choose associated spell or power: Subtitle is just "Spell" or Psionic
   category. It should be something like:
   "Preserver Level 5", "Psionic Psychokinesis", "Cleric Fire Level 2"
   - The format is `{Spell/Power Class} [Subcategory] [Level]`
   - Preserver has Class (always Preserver) and Level
   - Psionic has Class (always psionic) and Subcategory
   - Cleric has everything: Class (always Cleric), Subcategory and Level.
   Use alignment with these three sub-fields so they are aligned with their
   peers in other list items. Use different colors for different Classes,
   different subcategories (selecting colors for the element subcategories for
   clerics should be easy, cosmos is probably a bright shade of white, while air
   is light/sky blue and water is deep blue).
