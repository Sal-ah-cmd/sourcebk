cmake_minimum_required(VERSION 3.25)
project(shim C)
set(CMAKE_MSVC_RUNTIME_LIBRARY MultiThreaded)
add_executable(shim shim.c)
