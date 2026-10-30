# World traffic sign artwork

A-7, C-12, D-1 and B-20 textures are 512 px transparent rasterizations of the supplied original SVG files in [App/UI/Art/Signs](../../App/UI/Art/Signs/). Their original source and license records remain in [SOURCES.json](../../App/UI/Art/Signs/SOURCES.json) and [Art/SOURCES.md](../../App/UI/Art/SOURCES.md).

The SVG geometry, text and colours are unchanged. A-7 is fitted without stretching inside the square texture. Rasterization was performed once with installed Chromium at 512×512 and a transparent background. Runtime materials reference these shared textures through URP Unlit with alpha clipping; no runtime SVG conversion, cameras or per-sign texture/material copies are used. Original SVG files remain the editable source and the textures must be regenerated when that source changes.


Extended in E12: D-6, D-42/D-43, D-7/D-8, D-9/D-10, standard B-33 values, B-34-40/B-34-50 and B-42 use the corresponding SVGs from the same source directory and license registry. B-33-blank removes only the numeral group from B-33-50.svg. B-42-overlay preserves the original outline/stripe with its white background removed. Custom values use the copied RoadNumerals.ttf generated from the original numeral outlines; provenance is in App/UI/Fonts/RoadNumerals-SOURCES.md. These resources are shared by all world instances. No per-frame rasterization is performed.
