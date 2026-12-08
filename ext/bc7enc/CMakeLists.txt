# bc7enc, the command line tool of ext/bc7enc_rdo, which compresses textures to BC1 to BC7. Built by ext/build-bc7enc.sh
#
# In place of ext/bc7enc_rdo's own CMakeLists.txt, which always builds with OpenMP: the tool would then need an OpenMP library that isn't
# always installed (vcomp140.dll on Windows, libgomp on Linux), and Apple's compiler has none. Without it, the tool uses one CPU core;
# Assetyard runs several at once instead (TextureEncoder.cs). Also without bc7e.ispc, which needs Intel's ISPC compiler
cmake_minimum_required(VERSION 3.22)
project(bc7enc LANGUAGES CXX)

set(BC7ENC_RDO_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../bc7enc_rdo")

# test.cpp is the command line tool
add_executable(bc7enc
    "${BC7ENC_RDO_DIR}/test.cpp"
    "${BC7ENC_RDO_DIR}/bc7enc.cpp"
    "${BC7ENC_RDO_DIR}/bc7decomp.cpp"
    "${BC7ENC_RDO_DIR}/bc7decomp_ref.cpp"
    "${BC7ENC_RDO_DIR}/ert.cpp"
    "${BC7ENC_RDO_DIR}/lodepng.cpp"
    "${BC7ENC_RDO_DIR}/rdo_bc_encoder.cpp"
    "${BC7ENC_RDO_DIR}/rgbcx.cpp"
    "${BC7ENC_RDO_DIR}/utils.cpp")
target_compile_features(bc7enc PRIVATE cxx_std_11)

# As in ext/bc7enc_rdo's CMakeLists.txt: the code was tested the most with Visual C++, which doesn't assume strict aliasing
if(NOT MSVC)
    target_compile_options(bc7enc PRIVATE -fno-strict-aliasing)
    target_link_libraries(bc7enc PRIVATE m)
endif()
