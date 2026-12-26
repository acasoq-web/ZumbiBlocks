# Site

`python build.py` builds everything into `public` from the Unity project in `../ZumbiBlocks`. It needs `pip install markdown pygments pillow`, and
Chrome or Edge for the PDFs. After a new version, pass the folder made by `make_release.py`: `python build.py <folder>`.

| File | What to change there |
| --- | --- |
| `site.json` | Version, addresses and the YouTube videos. With a video id, the page shows YouTube instead of its own copy of the trailer |
| `pages/index.pt.html`, `pages/index.en.html` | Texts of the first page |
| `build.py` | Menu, footer and descriptions of the mods |
| `assets` | Style and script |
| `img`, `video` | Pictures and videos |

To look at it, open `public/index.html`. GitHub Pages shows it when the repository is public.
