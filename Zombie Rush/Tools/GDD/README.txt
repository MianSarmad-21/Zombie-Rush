GDD build (second edition, 2026-12-03), laid out after Docs/silent-hill-design-document. Reference.docx:
same chapters and sections in the same order, boxed contents with P numbers, no figure captions,
photo-framed characters and monsters with hits-to-kill tables, white flowcharts, numbered functional
requirements, mock up screens, maps in the level overview, Publisher / Url bibliography.
Two sections are renamed because the game has no such content: Multiple Endings -> Endings, Puzzles -> Zone Expansion.

1. Renders (Blender 5.2, -b --factory-startup):
   gun_showcase.py   <blend> -- <out.png> -1 <objects> [<obj>=<texture prefix>;...]   (pistol: FP_Pistol2_Source.blend, shotgun: FP_Shotgun2.blend)
   zombie_showcase.py <Name>_Rig.blend -- <out.png> 1                                   (full body, Idle)
   zombie_face.py     <Name>_Rig.blend -- <out.png> 1 Idle 0.35 face                    (cover strip faces)
   composite.py puts gun and zombie renders on the dark studio background.
2. Maps: top-down ortho renders Docs/GDD_Shots/Map_City_raw.png / Map_Haven_raw.png from Unity (fog off, lodBias 50 for the render only).
3. gdd_art.py: cover (Cover_A4.png), styled maps, photo frames, white flowcharts.
4. build_gdd3.py [pages.json] writes Docs/Zombie_Rush_GDD.docx from Docs/Zombie_Rush_GDD_2026-10-29.docx (header, footer, styles, preface).
   word_pages.ps1 -doc <docx> -json <pages.json> [-pdf <pdf>] reads each heading's page from Word (and exports the PDF).
   Run build -> word_pages -> build with the json -> word_pages again until the numbers stop changing.
Scratch paths inside the scripts point at the session scratchpad: change them before reuse.
