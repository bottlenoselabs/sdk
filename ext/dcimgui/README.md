# dcimgui

A C API for [Dear ImGui](https://github.com/ocornut/imgui), which is C++. C# can't call C++, and c2ffi can't read it.

`dcimgui.h`, `dcimgui.cpp` and `LICENSE.txt` are copied unchanged from the [dear_bindings](https://github.com/dearimgui/dear_bindings) release `DearBindings_v0.29_ImGui_v1.93.1-docking`, which generates them from ImGui's headers. They only work with the same version of ImGui, so always change them together with the `ext/imgui` submodule.

`CMakeLists.txt` is this repository's own. `ext/build-imgui.sh` uses it to build ImGui and this C API as one native library, `dcimgui`.
