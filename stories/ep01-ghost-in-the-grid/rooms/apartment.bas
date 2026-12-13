' Capsule 4411 - where Kai wakes up.

Dim r = Story.Room("apartment")
r.Title = "Capsule 4411, Neo-Kowloon"
r.Description = "A six-square-metre cell above a fry shop. Acid rain beats against the only window. On the table an old cyberdeck, and on the chair your synthetic leather jacket. The sliding door opens onto the alley."
r.Exit("east", "street")

r.Contains("deck")
r.Contains("jacket")
r.Contains("window")

' scene: background, sprites (placed by item), effects, where Kai stands
r.Background("scenes/apartment.png")
r.ItemSprite("deck", "sprites/deck.png", 46, 57, 11)
r.ItemSprite("jacket", "sprites/jacket.png", 22.5, 73, 25)
r.ItemSprite("chip", "sprites/chip.png", 55, 57, 5)
r.ItemSprite("chip2", "sprites/chip.png", 58, 57, 5)
r.Effect("windowRain").Region(43, 12, 35, 31).Set("density", 40)
r.Player(63, 96, 40)

' Searching the jacket reveals the two credit chips (once).
Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "examine" And obj = "jacket" And Not g.Flag("chip_found") Then
        g.SetFlag("chip_found")
        g.Spawn("chip")
        g.Spawn("chip2")
        g.Say("Synthetic leather with heat-stitched seams. Rummaging in the inner pocket you find two credit chips, 500 credits each!")
        Return True
    End If
    Return False
End Function
