# UI artwork provenance

Icons: Lucide 0.468.0, exported from the official package retained in Docs/Prototypes/road-editor/vendor/lucide.min.js. ISC license including Feather attribution is in LUCIDE-LICENSE.txt.

Road/junction/roundabout thumb-*.png: generated in the Unity Editor by BuildThumbnailCache, using the actual RoadProfiles/JunctionTemplates, RoadRenderWorld, RoadAsphalt/RoadMarkings materials and TrafficSim/Road shader. The cache updates after source changes and is not rendered at runtime. No external image generator was used.

Remaining thumb-*.png and preview-*.png: raster exports at 2× scale from the authored TrafficSim HTML prototype in Docs/Prototypes/road-editor. Static property previews are migration-step visuals; dynamic native visuals replace them during UI interaction implementation.

Signs/*.svg: original vector files downloaded from Wikimedia Commons, with explicitly marked background-removal/overlay derivatives in SOURCES.json; file-page and download URLs with licensing references are retained in Signs/SOURCES.json. The catalog uses D-42, D-7, D-9, B-33-50, D-1 and A-7 directly as UI Toolkit VectorImage assets. These replace the prototype's simplified illustrations. B-20 was supplied by the user from the same Commons source and is now also used directly. The unused B-34-50 download remains unavailable. No SVG runtime package was added: Unity's built-in vector importer is used.

Outfit fonts and OFL license are in ../Fonts. Sources retained in Docs/Prototypes/road-editor/vendor/fonts.

D-6.svg: original public-domain file by Szczepan1990, https://commons.wikimedia.org/wiki/File:PL_road_sign_D-6.svg. Signal/crossing catalog and property illustrations now use native repaint-on-change drawing in BuildTrafficPreviews.cs, with this original D-6 VectorImage. The temporary hand texture was removed; BuildSystemCursor now loads the native Windows IDC_HAND resource.

B-34-50 and B-33-10/20 use original SVG glyphs. B-42 is the original unnumbered end board. P-9-glyph is the public-domain Bandurr P-9 with only its gray background removed. P-8a is drawn natively from published Polish short-arrow proportions (Dziennik Ustaw 2003 no.220 item2181, annex 2, figure3.2.1.2), pending the source SVG. Remaining speed numbers still use a dynamic fallback; do not describe that fallback typeface as an original road-sign font. Pending downloads are listed in Docs/UI_ASSETS_TO_DOWNLOAD.md.


## User-supplied collection update

The full supplied SVG collection is retained in Signs (original files were left in Temp). Standard B-33 values 5/10/20/30/40/50/60/70/80/90/100/110/120/130/140 and B-34-40/-50 use their original VectorImage assets. RoadNumerals.ttf provides the original B-33 digit outlines for other integer values; no Outfit characters are used on those signs. Sources and changes are in Signs/SOURCES.json and ../Fonts/RoadNumerals-SOURCES.md.

P-8a and its background-free derivative: Felix.leg, CC BY-SA 3.0, https://commons.wikimedia.org/wiki/File:Znak_P-8a.svg ; license https://creativecommons.org/licenses/by-sa/3.0/ . P-8a-glyph.svg retains the source paths, with only the gray background removed and explicit viewport added. Its derivative remains under CC BY-SA 3.0. Other original supplied symbols retain their file-page licensing and embedded metadata.

S-5 and isolated white silhouettes: Szczepan1990, public domain, https://commons.wikimedia.org/wiki/File:Sygnalizator_S-5.svg . The two silhouette derivatives preserve all geometric transforms, isolate red/green figures and replace fill with white to allow state-dependent tinting. They are used in pedestrian signal previews and thumbnails.

The former BuildSystemCursor native polling controller was removed. windows-hand.png is a one-time 32×32 capture of the machine's stock Windows IDC_HAND, with its original hotspot (6,0). UI Toolkit alone sets this texture as the runtime cursor through USS. No application-side native SetCursor loop or timer remains. This texture is not claimed to be a redistributable official Windows SVG.
