# Doudi Launcher website

This folder is the GitHub Pages source for the public Doudi Launcher site.

- `index.html` — main page, with a "What's new in 4.1.0" bento section
- `styles.css` — theme, colour tint tiles, hero orbs, bento grid and responsive layout
- `app.js` — screenshot carousel, theme toggle, mobile menu, spring motion, card scroll reveal, scroll progress bar, active nav link, hover spotlight, window tilt, back-to-top and live release data
- `assets/` — public doodle icon, favicon, social card and public app screenshots
- `404.html` — not-found page
- `.nojekyll` — serve every static file as-is

## How updates reflect

The site is published from the public repository `master` branch, `/docs` folder.
Every launcher change that lands on `master` publishes the site again.

The page also reads the latest **public** GitHub release when it loads:

- the version label
- the direct download link for `DoudiLauncher.exe`
- the file size and release date
- the release notes

New public releases therefore appear on the site without editing the HTML.
If the GitHub API is unavailable, the download button still points to
`releases/latest/download/DoudiLauncher.exe` and the page links to the release page.

## When the public app UI changes

1. Take fresh screenshots from the public exe in a sandbox folder with a sample library.
2. Replace `assets/screenshot-details.png`, `assets/screenshot-grid.png` or
   `assets/screenshot-metadata.png`.
3. Update the matching feature text from the public README.
4. Keep the site public-build only, games-only and free of non-public assets or text.
5. Commit the changes to the public repo and push `master`.
