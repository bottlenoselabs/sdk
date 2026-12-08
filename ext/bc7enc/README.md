# bc7enc

How this repository builds `bc7enc`, the command line tool of [bc7enc_rdo](https://github.com/richgel999/bc7enc_rdo) (the `ext/bc7enc_rdo` submodule), which compresses textures to BC1 to BC7. Assetyard runs it to cook images into textures that GPUs read compressed.

`CMakeLists.txt` is this repository's own. `ext/build-bc7enc.sh` uses it in place of the one in `ext/bc7enc_rdo`, which always builds with OpenMP, so that the tool needs no OpenMP library: Windows and Linux don't always have one, and Apple's compiler has none. The tool then uses one CPU core, and Assetyard runs several at once.
