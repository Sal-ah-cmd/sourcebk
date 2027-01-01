cmake_minimum_required(VERSION 3.25)
project(rust C)
set(CMAKE_MSVC_RUNTIME_LIBRARY MultiThreaded)
add_executable(starter starter.c)
# Only the file with the machine code. It goes into programs that are linked in many ways, so it mustn't ask for any library.
add_library(paths OBJECT paths.c)
target_compile_options(paths PRIVATE /Zl /GS- /GL- /O1)
