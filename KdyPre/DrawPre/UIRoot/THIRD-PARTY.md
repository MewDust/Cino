# UI resources

DrawPre uses uimoe 0.1.0 by uimoe contributors under the MIT license.

- Repository: https://github.com/metdxt/uimoe
- Reviewed source commit: 145c3662585323cd9d1ab998f5cf48677d7e4243
- Distributed package: https://registry.npmjs.org/@metdxt/uimoe/-/uimoe-0.1.0.tgz
- Bundled files: vendor/uimoe/uimoe.css, uimoe.js, svg-B8uUaKcr.js
- License: vendor/uimoe/LICENSE (preserved in full)

The DrawPre layout, plugin bridge and data tables were added for DrawPre. The logo, cat mascot, sparkles, counter and button-click heart/star particles use uimoe's original components and burst() helper. DrawPre bounds concurrent bursts and clears transient particles on scrolling or hiding. Its original outline, sticker shadow, gloss and dotted background tokens are preserved. The package is bundled locally; no CDN, remote fonts, telemetry, network listener or image API is required at runtime.

The in-game host uses the WebView API supplied by the installed Dalamud build. No Chromium or WebView runtime binaries are redistributed by DrawPre.

## Fonts

Local Latin subsets of the two typefaces recommended by uimoe are bundled under SIL Open Font License 1.1. Chinese text uses the system's Microsoft YaHei UI / Microsoft YaHei fallback. Font requests are served from the plugin package, not Google at runtime.

- Mochiy Pop One 400, Google Fonts version v12. Copyright 2020 The Mochiypop Project Authors. Source: https://github.com/google/fonts/tree/main/ofl/mochiypopone . License: vendor/fonts/MochiyPopOne-OFL.txt.
- M PLUS Rounded 1c 400 and 700, Google Fonts version v22. Copyright 2016 The Rounded M+ Project Authors. Source: https://github.com/google/fonts/tree/main/ofl/roundedmplus1c . License: vendor/fonts/MPLUSRounded1c-OFL.txt.
- Subsets were supplied by the Google Fonts CSS API with the printable ASCII character set (U+0020–U+007E). Bundled TTF files are unmodified API responses.
