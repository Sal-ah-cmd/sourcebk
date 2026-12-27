cmake_minimum_required(VERSION 3.25)
project(git C)
set(CMAKE_MSVC_RUNTIME_LIBRARY MultiThreaded)
add_executable(git git.c)
