# Microsoft Store listing: Light Video Downloader

Copy each field into Partner Center. The order follows Partner Center's pages. Language: English (United States).
The Store name is **Light Video Downloader** (it must match the name reserved in Partner Center exactly). This text
describes the **Store edition**: the download tools ship inside the package and update with the app, so it never
mentions downloading tools on first run or "Check for updates".

Brand care: the supported sites are named only to say what the app works with (descriptive use), never in the
name, icon, short description or screenshots' captions, and the description states there's no affiliation.

## Status

- 2026-12-12: version 1.0.0.0 submitted for certification (Store ID 9MVTSX9SGRVD), set to publish automatically once
  it passes. Before each new release: rebuild with `build/build-msix.ps1 -RefreshTools` (current yt-dlp), bump
  `<Version>` in the csproj, and fill "What's new in this version".

---

## Pricing and availability

- **Markets:** all markets
- **Visibility:** Public audience, discoverable in the Store
- **Pricing:** Free (no trial, no in-app purchases)
- **Release:** as soon as it passes certification

## Properties

- **Category:** Photo & video (no subcategory)
- **Privacy policy URL:** https://lucasriechelmann.github.io/LightVideoDownloader/privacy.html
- **Website:** https://lucasriechelmann.github.io/LightVideoDownloader/
- **Support contact info:** https://github.com/lucasriechelmann/LightVideoDownloader/issues
- **"Does this product access, collect, or transmit personal information?"** Yes (runFullTrust makes Partner Center require it), with the privacy policy URL above.
- **Product declarations:**
  - Leave "This product has been tested to meet accessibility guidelines" **unticked**: nobody has gone through the app with Narrator yet.
  - Leave "Customers can install this product to alternate drives or removable storage" ticked (the default).
- **System requirements:** none to tick. The manifest already says Windows 10 1809 or later, x64.

## Age ratings (IARC questionnaire)

- **Category:** "All Other App Types"
- Answer **No** to every question: no violence, no user-to-user communication or sharing, no location, no purchases,
  no ads, not a web browser or search engine. The app shows only the title and thumbnail of the link the user pastes;
  it hosts and curates no content of its own.
- The expected rating is **3+ / Everyone** in every region.
- The IARC terms checkbox attests your age of majority: **you tick it and Save**.

## Store listing

### Product name
Light Video Downloader

### Short description
Paste a link, pick a format, download. Save videos as MP4, MKV or WEBM up to the best available quality, or keep just the audio as MP3, M4A, OPUS, FLAC or WAV. Playlists too. No account, no ads.

### Description

Light Video Downloader is a free, simple Windows app for saving online videos and audio in the format you want.

PASTE, PREVIEW, DOWNLOAD
Paste a link and press Analyze to see the title, thumbnail and length. Choose a format and press Download. That's it.

VIDEO OR AUDIO, YOUR FORMAT
• Video: MP4, MKV or WEBM
• Quality: best available, or cap it at 2160p, 1440p, 1080p, 720p, 480p or 360p
• Audio only: MP3, M4A, OPUS, FLAC or WAV, at the best available quality or 320, 192 or 128 kbps
• MP4 downloads prefer H.264 and AAC so they play everywhere

PLAYLISTS
Paste a playlist link to see every entry, then tick the ones you want, or select all.

A DOWNLOAD QUEUE
Each download shows its progress, speed and time left. Cancel any of them, open the folder when it's done, and choose how many run at the same time.

WORKS WITH MANY SITES
Works with YouTube, Facebook, Instagram, TikTok, X and many other video sites. Videos that need you to be signed in can be downloaded by letting the app use the cookies from your browser (optional, off by default).

MADE FOR WINDOWS 11
Fluent design with Mica, light and dark themes that follow Windows, and your choices remembered between runs.

PRIVATE
No account, no ads, no analytics, no telemetry. The app only contacts the sites whose links you paste.

Please download only content you own or have permission to download, and respect each site's terms of service. Light Video Downloader is an independent app and is not affiliated with, endorsed by or sponsored by any of the sites it works with.

Free and open source under the MIT License: https://github.com/lucasriechelmann/LightVideoDownloader
Uses yt-dlp, FFmpeg (LGPL) and Deno, included with the app; their licences are in the app's tools folder.

### What's new in this version
Leave empty on the first submission.

### Product features (up to 20, 200 characters each)
1. Paste a link, preview its title, thumbnail and length, then download
2. Video as MP4, MKV or WEBM, from 360p up to the best available quality
3. Audio only as MP3, M4A, OPUS, FLAC or WAV, up to 320 kbps
4. Playlists: tick the entries you want, or select all
5. Download queue with progress, speed, time left and cancel
6. Choose how many downloads run at the same time
7. Pick your download folder; it's remembered between runs
8. Optional use of your browser's cookies for videos that need you signed in
9. Light and dark Fluent design with Mica that follows Windows
10. No account, no ads, no analytics, no telemetry

### Keywords (7, up to 40 characters each, 21 words in total)
video downloader · audio downloader · mp3 converter · mp4 · playlist downloader · save video · yt-dlp

### Copyright and trademark info
© 2026 Lucas Riechelmann Ramos. MIT License. All product names and trademarks belong to their owners; this app is not affiliated with them.

### Additional license terms
Leave empty: the Store's standard license applies.

### Screenshots
`build/store/screenshots/*.png`, 1920×1080, made with `build/store/screenshots/shoot.ps1` (Debug build on a scratch
data folder via `LVD_DATA_DIR`, never real data), using Blender Foundation open movies (Creative Commons). Upload in
this order, with these captions:
1. `1-analyze.png`: Paste a link to see the title, thumbnail and length
2. `2-playlist.png`: Pick the playlist entries you want
3. `3-queue.png`: Download several at once, as MP3 or any format you choose
4. `4-audio-light.png`: Keep just the audio, in light or dark mode

### Store logos
Optional. Without them, the Store uses the package logos (`build/store/Assets/`).

## Submission options

### Restricted capability justification (runFullTrust, at most 500 characters)
> Light Video Downloader is a .NET 10 Avalonia desktop app packaged as MSIX. It needs full trust to run the yt-dlp, FFmpeg and Deno programs included in its package (they download the media and merge or convert it) and to save files to the folder the user chooses, which can be anywhere on the PC. It is a classic Win32 desktop app; it downloads no executable code after install.

## Additional testing information (notes for certification, at most 6000 characters)

> Light Video Downloader is a .NET 10 desktop app (Avalonia UI), packaged as MSIX with the runFullTrust capability. No account or sign-in is needed.
>
> To test: paste https://www.youtube.com/watch?v=aqz-KE-bpKQ (Big Buck Bunny, Blender Foundation, Creative Commons Attribution) into the Link box and press Analyze. Choose Video or Audio only and a format, then press Download. The file is saved to the folder shown under "Save to" (the user's Videos folder by default) and the folder button next to a finished download opens it.
>
> The download engine is yt-dlp (Unlicense), with FFmpeg (LGPL build) for merging and audio conversion and Deno (MIT) as the JavaScript runtime yt-dlp needs for some sites. All three are included unmodified in the package's tools folder, with their licences and source locations in tools\THIRD-PARTY-NOTICES.txt. The Store edition detects that it runs packaged and never downloads or updates executables: new tool versions arrive only as Store updates.
>
> The app makes no network requests of its own: no update check, no telemetry, no ads. It only contacts the sites whose links the user pastes. The optional "Use cookies from browser" setting (off by default) lets yt-dlp read the chosen browser's cookies locally, for videos that need the user to be signed in; they are sent only to that site.
>
> The Store listing and the website tell users to download only content they own or have permission to download, and state that the app is not affiliated with the sites it works with. Nothing is sold and no features are locked.
