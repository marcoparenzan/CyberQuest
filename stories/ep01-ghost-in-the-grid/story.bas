' CyberQuest - episode 1: GHOST IN THE GRID
' Entry point of the story. It declares the story, imports the items and one module per room
' (the alias of a room module must be the room id) and holds the rules that apply everywhere.
' Everything here is English: logic, ids and texts. Other languages live in lang/<code>.bas.

Story.Title = "Ghost in the Grid"
Story.Intro = "YEAR 2087. You are Kai, a street netrunner. Kuroda Corp has wiped your ID from the net. To get it back you must break into their data core. You need: a deck, a program to break ICE (intrusion countermeasures) and an access key. Type what you want to do, the way you would say it out loud. ('help' for hints)"
Story.Start = "apartment"
Story.PlayerSprite = "sprites/kai.png"

Import "items" As Items
Import "rooms/apartment" As apartment
Import "rooms/street" As street
Import "rooms/club" As club
Import "rooms/net" As net

' ---- rules valid in every room ----

Function JackIn(g)
    If Not g.Has("deck") Then
        g.Say("You need a cyberdeck to connect.")
        Return True
    End If
    If g.Room = "net" Then
        g.Say("You are already in the net.")
        Return True
    End If
    g.Say("You plug the jack into your neck. The world dissolves into blue...")
    g.GoTo("net")
    Return True
End Function

Function OnVerb(g, verb, obj, target) As Boolean
    If verb = "jack_in" Then
        Return JackIn(g)
    End If
    If verb = "use" And (obj = "deck" Or target = "deck") Then
        Return JackIn(g)
    End If
    If verb = "jack_out" Then
        If g.Room <> "net" Then
            g.Say("You are already in the real world. Sadly.")
            Return True
        End If
        g.Say("You rip out the jack. Reality slams back into you.")
        g.GoTo(g.Previous)
        Return True
    End If
    Return False
End Function
