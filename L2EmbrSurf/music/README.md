# Surf map music

L2EmbrSurf plays its own music on surf maps that have a track. The tracks are not in this repo
(they are copyrighted songs); put them in the game folder:

    Embr/BepInEx/plugins/L2EmbrSurf/music/song1.ogg   -> Skyline (SurfFirstAve)
    Embr/BepInEx/plugins/L2EmbrSurf/music/song2.ogg   -> Canyon Run (SurfCanyon)

Files must be Ogg Vorbis. To convert any song (mp3, m4a, wav...) with ffmpeg:

    ffmpeg -i input.mp3 -map 0:a -af loudnorm=I=-16:TP=-1.5:LRA=11 -ar 44100 -c:a libvorbis -q:a 5 song1.ogg

Which map plays which file, and the title shown on the tablet, is set in
`BepInEx/config/com.embrmods.l2embrsurf.cfg`, section `[Music]`, key `Tracks`
(`Scene=file.ogg|Title`, comma separated). The music plays through Embr's own Music channel, so the
Music slider in the game's settings controls it.
