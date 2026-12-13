' Items, scenery and characters of the episode. Where they stand is declared by the rooms (Contains).
' Ids and aliases are English; other languages add their own words in lang/<code>.bas (Lang.Aliases).

Dim deck = Story.Item("deck", "cyberdeck", "A worn Ono-Sendai Cyberspace 7 with a scratched logo. It still works.")
deck.Aliases("deck, cyberdeck, computer, console, laptop")
deck.Icon = "sprites/deck.png"

Dim chip = Story.Item("chip", "credit chip", "A 500-credit chip, all that is left of your savings.")
chip.Aliases("chip, credit chip, credits, money, cash")
chip.Icon = "sprites/chip.png"

Dim chip2 = Story.Item("chip2", "credit chip (spare)", "A second 500-credit chip, hidden in the lining.")
chip2.Aliases("chip, credit chip, credits, money, cash")
chip2.Icon = "sprites/chip.png"

Dim icebreaker = Story.Item("icebreaker", "icebreaker", "'Mantis v2': a program for forcing mid-class ICE. Illegal in 14 systems.")
icebreaker.Aliases("icebreaker, mantis, program, breaker")
icebreaker.Icon = "sprites/icebreaker.png"

Dim shard = Story.Item("shard", "data shard", "A data shard holding the access key to the Kuroda core.")
shard.Aliases("shard, data shard, key, access key, code")
shard.Icon = "sprites/shard.png"

Dim jacket = Story.Item("jacket", "jacket", "Synthetic leather with heat-stitched seams. There is something stiff in the inner pocket.")
jacket.Aliases("jacket, coat").Fixed()

Dim window = Story.Item("window", "window", "Down in the alley a police drone scans the passers-by. Above the rooftops the Kuroda tower dominates the city.")
window.Aliases("window, glass").Fixed()

Dim ice = Story.Item("ice", "ICE", "A Sphinx-class ICE: red eyes, a body of code. You would need an icebreaker to get past it.")
ice.Aliases("ice, sphinx, guardian").Fixed()

Dim core = Story.Item("core", "core", "The Kuroda data core: a black portal waiting for the right key.")
core.Aliases("core, portal, tower").Fixed()

Dim rattler = Story.Npc("rattler", "Rattler", "Rattler: a plastic coat, a chrome left arm, a smile with three gold teeth. He has a case full of software.")
rattler.Aliases("rattler, vendor, seller, merchant, peddler, guy, man")

Dim mira = Story.Npc("mira", "Mira", "Mira: electric-blue hair, a red mechanical eye that zooms in on you. She wipes a glass with a bored look.")
mira.Aliases("mira, bartender, barmaid, ex-netrunner, woman, girl")
