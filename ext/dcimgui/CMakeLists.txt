# Dear ImGui (ext/imgui) and its C API as one shared library. Built by ext/build-imgui.sh
cmake_minimum_required(VERSION 3.22)
project(dcimgui LANGUAGES CXX)

set(IMGUI_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../imgui")

# No backends: those would link to SDL. Input and drawing are for C# to do
add_library(dcimgui SHARED
    dcimgui.cpp
    "${IMGUI_DIR}/imgui.cpp"
    "${IMGUI_DIR}/imgui_demo.cpp"
    "${IMGUI_DIR}/imgui_draw.cpp"
    "${IMGUI_DIR}/imgui_tables.cpp"
    "${IMGUI_DIR}/imgui_widgets.cpp")
target_include_directories(dcimgui PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}" "${IMGUI_DIR}")
target_compile_features(dcimgui PRIVATE cxx_std_17)
set_target_properties(dcimgui PROPERTIES CXX_VISIBILITY_PRESET hidden VISIBILITY_INLINES_HIDDEN ON)

# The same as in bindgen/ImGui/config-extract.json: it changes which functions and fields there are
target_compile_definitions(dcimgui PRIVATE IMGUI_DISABLE_OBSOLETE_FUNCTIONS)

# Export the C API only
if(WIN32)
    target_compile_definitions(dcimgui PRIVATE "CIMGUI_API=extern \"C\" __declspec(dllexport)")
    target_link_libraries(dcimgui PRIVATE imm32)
else()
    target_compile_definitions(dcimgui PRIVATE "CIMGUI_API=extern \"C\" __attribute__((visibility(\"default\")))")
endif()
