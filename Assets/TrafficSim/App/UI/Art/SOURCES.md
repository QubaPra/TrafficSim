# UI artwork provenance

Icons: Lucide 0.468.0, exported from the official package retained in Docs/Prototypes/road-editor/vendor/lucide.min.js. ISC license including Feather attribution is in LUCIDE-LICENSE.txt.

Road/junction/roundabout thumb-*.png: generated in the Unity Editor by BuildThumbnailCache, using the actual RoadProfiles/JunctionTemplates, RoadRenderWorld, RoadAsphalt/RoadMarkings materials and TrafficSim/Road shader. The cache updates after source changes and is not rendered at runtime. No external image generator was used.

Remaining thumb-*.png and preview-*.png: raster exports at 2× scale from the authored TrafficSim HTML prototype in Docs/Prototypes/road-editor. Static property previews are migration-step visuals; dynamic native visuals replace them during UI interaction implementation.

Signs/*.svg: unmodified original vector files downloaded from Wikimedia Commons; file-page and download URLs with licensing references are retained in Signs/SOURCES.json. The catalog uses D-42, D-7, D-9, B-33-50, D-1 and A-7 directly as UI Toolkit VectorImage assets. These replace the prototype's simplified illustrations. B-20 was supplied by the user from the same Commons source and is now also used directly. The unused B-34-50 download remains unavailable. No SVG runtime package was added: Unity's built-in vector importer is used.

Outfit fonts and OFL license are in ../Fonts. Sources retained in Docs/Prototypes/road-editor/vendor/fonts.
