' Chrome Lotus - Mira trades the access key for a credit chip.

Dim r = Story.Room("club")
r.Title = "Chrome Lotus"
r.Description = "Bass rattles your sternum. Dancers with glowing implants, synthetic smoke. Behind the bar, Mira, an ex-netrunner with a red mechanical eye, watches you. The exit to the alley is to the west."
r.Exit("west", "street")
r.Contains("mira")

r.Background("scenes/club.png")
r.NpcSprite("mira", "sprites/mira.png", 62, 48, 36).Bob(1)
r.Effect("pulse").Color("255,45,149").Set("alpha", 0.06).Set("speed", 350).Region(0, 60, 100, 40)
r.Player(30, 96, 42)

Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "talk" And target = "mira" Then
        If g.Flag("shard_given") Then
            g.Say("Mira: «I have already given you everything. Go, before I change my mind.»")
        Else
            If Not g.Flag("mira_asked") Then
                g.SetFlag("mira_asked")
                g.Say("Mira: «Kai... I smell Kuroda on you. I would give you a data shard with the core key, but I have stopped doing favours. Bring me something precious, like... a credit chip.»")
            Else
                g.Say("Mira: «A chip and the shard is yours. Think about it.»")
            End If
        End If
        Return True
    End If

    If verb = "give" Then
        ' the parser may report the recipient as the object ("give the money to the bartender")
        Dim what = obj
        Dim who = target
        If what = "mira" And who = "" Then
            what = ""
            who = "mira"
        End If
        If who <> "mira" And who <> "" Then
            Return False
        End If
        If what = "" Then
            If g.Has("chip") Then
                what = "chip"
            End If
            If what = "" And g.Has("chip2") Then
                what = "chip2"
            End If
        End If
        If what = "" Then
            g.Say("You don't have anything like that.")
            Return True
        End If
        If Not g.Has(what) Then
            g.Say("You don't have anything like that.")
            Return True
        End If
        If what = "chip" Or what = "chip2" Then
            g.Remove(what)
            g.Give("shard")
            g.SetFlag("shard_given")
            g.Say("Mira makes the chip disappear, then slips a data shard into your hand. «Good luck, netrunner.»")
        Else
            g.Say("Mira doesn't seem interested.")
        End If
        Return True
    End If
    Return False
End Function
