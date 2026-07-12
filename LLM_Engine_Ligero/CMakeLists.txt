cmake_minimum_required(VERSION 3.15)
project(LLMEngineLigero C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Optimizaciones extremas para Intel Core i5-1334U (Raptor Lake 13th Gen)
if (MSVC)
    set(CMAKE_CXX_FLAGS "${CMAKE_CXX_FLAGS} /O2 /arch:AVX2")
    set(CMAKE_C_FLAGS "${CMAKE_C_FLAGS} /O2 /arch:AVX2")
else()
    set(CMAKE_CXX_FLAGS "${CMAKE_CXX_FLAGS} -O3 -mavx2 -mf16c -mfma -march=native")
    set(CMAKE_C_FLAGS "${CMAKE_C_FLAGS} -O3 -mavx2 -mf16c -mfma -march=native")
endif()

# Desactivar librerías dinámicas; forzar compilación estática
set(BUILD_SHARED_LIBS OFF)

# Integración de Llama.cpp forzada a CPU pura
set(LLAMA_CUBLAS OFF CACHE BOOL "Desactivar soporte CUDA" FORCE)
set(LLAMA_METAL OFF CACHE BOOL "Desactivar soporte Metal" FORCE)
set(LLAMA_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(LLAMA_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
add_subdirectory(vendor/llama.cpp)

# Integración de GLFW para ventana UI
set(GLFW_BUILD_DOCS OFF CACHE BOOL "" FORCE)
set(GLFW_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(GLFW_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)
add_subdirectory(vendor/glfw)

# Fuentes de Dear ImGui
set(IMGUI_DIR vendor/imgui)
file(GLOB IMGUI_SOURCES
    ${IMGUI_DIR}/imgui.cpp
    ${IMGUI_DIR}/imgui_draw.cpp
    ${IMGUI_DIR}/imgui_tables.cpp
    ${IMGUI_DIR}/imgui_widgets.cpp
    ${IMGUI_DIR}/backends/imgui_impl_glfw.cpp
    ${IMGUI_DIR}/backends/imgui_impl_opengl3.cpp
)

# Ejecutable principal
set(SOURCES
    src/main.cpp
    src/core_inference.cpp
    ${IMGUI_SOURCES}
)

if(WIN32)
    list(APPEND SOURCES src/app_icon.rc)
endif()

add_executable(${PROJECT_NAME} ${SOURCES})

# Rutas de inclusión
target_include_directories(${PROJECT_NAME} PRIVATE
    vendor/llama.cpp
    vendor/llama.cpp/common
    vendor/glfw/include
    ${IMGUI_DIR}
    ${IMGUI_DIR}/backends
    include
)

# Enlace de librerías compiladas
target_link_libraries(${PROJECT_NAME} PRIVATE
    llama
    ggml
    glfw
)

# Dependencias del Sistema Operativo para la Interfaz
if(WIN32)
    target_link_libraries(${PROJECT_NAME} PRIVATE opengl32 gdi32 shell32 ole32 delayimp.lib)
    set_target_properties(${PROJECT_NAME} PROPERTIES LINK_FLAGS "/DELAYLOAD:llama.dll /DELAYLOAD:ggml.dll /DELAYLOAD:ggml-base.dll /DELAYLOAD:ggml-cpu.dll")
elseif(APPLE)
    target_link_libraries(${PROJECT_NAME} PRIVATE "-framework OpenGL" "-framework Cocoa" "-framework IOKit" "-framework CoreVideo")
else()
    find_package(OpenGL REQUIRED)
    target_link_libraries(${PROJECT_NAME} PRIVATE OpenGL::GL dl pthread)
endif()

# DLL wrapper para C# / WinUI 3
add_library(LLMDll SHARED src/core_inference.cpp)
target_include_directories(LLMDll PRIVATE
    vendor/llama.cpp
    vendor/llama.cpp/common
    vendor/llama.cpp/ggml/include
    include
)
target_link_libraries(LLMDll PRIVATE llama ggml)
