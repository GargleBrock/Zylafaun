# Third-party code vendored for the native host

- `clap/` — the CLAP plugin API headers, verbatim from
  https://github.com/free-audio/clap at tag **1.2.10** (`include/clap/*`).
  MIT license, full text in `CLAP-LICENSE`. Header-only; nothing to build.
  To upgrade: download the new tag's zip, replace this folder's contents,
  update the tag named here, and rebuild `ZyClapHost.dll`.
- `pluginterfaces/` — the VST3 plugin interface definitions, verbatim from
  https://github.com/steinbergmedia/vst3_pluginterfaces at tag **v3.8.1_build_84**
  (its folders `base` and `vst`, without `base/doc.h`). MIT license, full text in
  `pluginterfaces/LICENSE.txt`. Only `base/funknown.cpp` and `base/coreiids.cpp` are
  compiled; the rest are headers. To upgrade: replace the two folders from the new
  tag, update the tag named here, and rebuild `ZyClapHost.dll`.
