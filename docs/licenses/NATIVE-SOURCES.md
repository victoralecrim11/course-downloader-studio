# Native dependency source and attribution

## FreeType

This software is based in part on the work of the FreeType Team (https://freetype.org/). For FreeType we elect the FreeType License (FTL), as an alternative to GPL, and retain the original license notices in the NuGet inventory.

## SkiaSharp and libgifcodec

The Linux native SkiaSharp 2.88.9 package identifies upstream commit [9699cdf046a989423a5e5eca68e7fd813486d81c](https://github.com/mono/SkiaSharp/tree/9699cdf046a989423a5e5eca68e7fd813486d81c), whose externals/skia gitlink is [4bed689c9c9eb77a120c6a9d54af6a572c85d1c2](https://github.com/mono/skia/tree/4bed689c9c9eb77a120c6a9d54af6a572c85d1c2). The latter's DEPS identifies libgifcodec commit d06d2a6d42baf6c0c91cacc28df2542a911d05fe from https://skia.googlesource.com/libgifcodec.

The complete unmodified source tree of this codec, including its original license notices and build definition, is available in the adjacent archive **libgifcodec-d06d2a6-source.zip**. It is also available from the upstream Git repository at that exact revision. The MPL-covered files (SkGifImageReader.cpp and SkGifImageReader.h) are made available under the Mozilla Public License version 1.1, which we elect from the alternatives offered by their original headers. Other files retain their upstream BSD licenses. See https://www.mozilla.org/en-US/MPL/1.1/ for the full MPL text. The original notices and alternative licensing rights are preserved. This project has not modified the codec. The archive is distributed alongside the application and embedded in its notices bundle, accessible through the settings export. No payment is required to obtain the source.

Archive generated with `git archive --format=zip --prefix=libgifcodec/ d06d2a6d42baf6c0c91cacc28df2542a911d05fe` from a verified upstream fetch. SHA-256: 01d038618bccc6f6e7fc6fcc97bd601e2c0c97ea5a8e1a517202f53842f7b510.

Skia's BUILD.gn lists the libmicrohttpd target only in tools guarded by skia_enable_tools; SkiaSharp's cake/native-shared.cake passes skia_enable_tools=false. This supports exclusion of libmicrohttpd from the reviewed upstream library build, but is not an independent reconstruction of its binary. Remaining native/runtime components and their notices still require review against the final restored inventory. AppImage is excluded from automated releases pending its separate source and runtime review.

Do not treat this file or the presence of a source archive as certification of all distribution obligations.
