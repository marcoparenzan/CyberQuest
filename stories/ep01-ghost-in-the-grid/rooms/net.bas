' Cyberspace, Kuroda Grid - break the ICE, then open the core with the shard.

Dim r = Story.Room("net")
r.Title = "Cyberspace - Kuroda Grid"
r.Description = "An endless grid of blue data. In the centre, the black ice tower of Kuroda Corp. In front of the core portal hovers an ICE: a sphinx of code with red eyes. You can leave the net with 'jack out'."
r.Contains("ice")
r.Contains("core")

r.Background("scenes/net.png")
r.Background("scenes/net_open.png").When("flag:ice_broken")
r.Sprite("sprites/ice.png", 50, 73, 40).When("!flag:ice_broken").Bob(3).Alpha(0.93)
r.Effect("pulse").Color("57,255,136").Set("alpha", 0.07).Set("speed", 300).Region(46, 50, 8, 20).When("flag:ice_broken")
r.Player(28, 97, 34)

Function OnDescribe(g)
    If Not g.Flag("ice_broken") Then
        g.Say("The ICE blocks your way.")
    End If
End Function

Function OnVerb(g, verb, obj, target) As Boolean
    ' there is nowhere to walk in the net: "go" / "exit" means disconnecting
    If verb = "go" Then
        g.Say("You rip out the jack. Reality slams back into you.")
        g.GoTo(g.Previous)
        Return True
    End If

    If verb = "use" Then
        Dim usesShard = obj = "shard" Or target = "shard" Or obj = "core" Or target = "core"
        Dim usesIce = obj = "ice" Or target = "ice" Or obj = "icebreaker" Or target = "icebreaker"

        If usesShard Then
            If Not g.Has("shard") Then
                g.Say("You need the access key.")
                Return True
            End If
            If Not g.Flag("ice_broken") Then
                g.Say("First you have to get past the ICE.")
                Return True
            End If
            g.Say("You insert the data shard. The Kuroda core opens like a flower of light. You restore your ID and leave a message on the server: «The ghost is back.»")
            g.Win("*** YOU WIN - CyberQuest completed in {0} moves ***", g.Moves)
            Return True
        End If

        If usesIce Then
            If g.Flag("ice_broken") Then
                g.Say("The ICE is already in pieces.")
                Return True
            End If
            If Not g.Has("icebreaker") Then
                g.Say("You have nothing to force the ICE with.")
                Return True
            End If
            g.SetFlag("ice_broken")
            g.Say("You throw the Mantis. A cascade of green glyphs bites the sphinx: the ICE screams in binary and disintegrates. The core portal is open. Now you need the key.")
            Return True
        End If
    End If
    Return False
End Function
