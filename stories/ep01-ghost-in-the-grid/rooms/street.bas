' Neon Alley - Rattler sells the icebreaker.

Dim r = Story.Room("street")
r.Title = "Neon Alley"
r.Description = "Holographic signs in Japanese and Cyrillic bleed light onto the puddles. A street vendor, Rattler, sells 'fell off a truck' hardware under a broken umbrella. To the west your capsule, to the east the entrance of the Chrome Lotus club."
r.Exit("west", "apartment")
r.Exit("east", "club")
r.Contains("rattler")

r.Background("scenes/street.png")
r.NpcSprite("rattler", "sprites/rattler.png", 41, 80, 52).Bob(1.2)
r.Effect("rain").Set("density", 110).Set("alpha", 0.3)
r.Player(62, 96, 40)

Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "talk" And target = "rattler" Then
        If g.Has("icebreaker") Then
            g.Say("Rattler: «You already have the Mantis, chummer. Don't mention my name to Kuroda.»")
        Else
            g.Say("Rattler: «Looking for 'Mantis v2'? Cuts through ICE like butter. 500 credits, no discounts.» (Try: 'buy icebreaker')")
        End If
        Return True
    End If

    If verb = "buy" Then
        If obj <> "" And obj <> "icebreaker" Then
            g.Say("Rattler: «I don't have that. Only the Mantis v2.»")
            Return True
        End If
        If g.Has("icebreaker") Then
            g.Say("You already have it.")
            Return True
        End If
        Dim money = ""
        If g.Has("chip") Then
            money = "chip"
        End If
        If money = "" And g.Has("chip2") Then
            money = "chip2"
        End If
        If money = "" Then
            g.Say("Rattler: «No credits, no software. Got a chip?»")
            Return True
        End If
        g.Remove(money)
        g.Give("icebreaker")
        g.Say("Rattler scans the chip with his chrome arm and hands you a data cube. You get: icebreaker 'Mantis v2'.")
        Return True
    End If
    Return False
End Function
