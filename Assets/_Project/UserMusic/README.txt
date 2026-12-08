Your own music (optional)
=========================
Drop ONE audio file (mp3 / ogg / wav) into:
  Menu/  -> plays on the main menu
  Game/  -> plays during runs
then run  Runner > Build Game Scene.  Empty folder = the built-in CC0 track is used.

Note: artist / label music is copyrighted. This folder is excluded from Git (.gitignore),
so the file is not published with the source code. A WebGL / Windows / Android build
still contains the track, so only share builds where you have the right to use it,
and name the artist in CREDITS.md.

Hologram voice (optional)
-------------------------
Hologram/holo_appear.ogg  = "audio [vocals] (1)" from 0:04.0 to 0:06.0  (played as she appears)
Hologram/holo_vanish.ogg  = "audio [vocals] (2)" from 0:34.0 to 0:35.5  (played as she vanishes)
Both were cut and loudness-normalised with ffmpeg from the files in Hologram/Source.
Hologram/holo_run.ogg     = "audio [vocals] (1)" from 0:07.8 to 0:11.3  (play mode: said as she appears at each SPEED UP; holo_vanish.ogg as she goes)
