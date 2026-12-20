cmake_minimum_required(VERSION 3.25)

project(gt_engine VERSION 0.8.0 LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

# Every binary (DLL, test runner) lands in one folder so the tests find the DLL.
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/lib)

include(FetchContent)

FetchContent_Declare(JUCE
    GIT_REPOSITORY https://github.com/juce-framework/JUCE.git
    GIT_TAG        8.0.17-security
    GIT_SHALLOW    TRUE)

FetchContent_Declare(Catch2
    GIT_REPOSITORY https://github.com/catchorg/Catch2.git
    GIT_TAG        v3.16.1
    GIT_SHALLOW    TRUE)

# Steinberg ASIO SDK 2.3.4 (dual licence: Steinberg ASIO / GPLv3). Headers only are used.
FetchContent_Declare(asiosdk
    URL      https://download.steinberg.net/sdk_downloads/ASIO-SDK_2.3.4_2025-10-15.zip
    URL_HASH SHA256=d5ebf0c20dd2c5f43771fd0c1418f4b361bf52434ee670097cfa6b3a335e2eca
    DOWNLOAD_EXTRACT_TIMESTAMP TRUE)

FetchContent_MakeAvailable(JUCE Catch2 asiosdk)

# --- gt_core: engine logic as a static library, shared by the DLL and the tests -------------
add_library(gt_core STATIC
    src/audio_callback.cpp
    src/engine.cpp
    src/note_detector.cpp
    src/transport.cpp
    src/guide.cpp
    src/announcer.cpp
    src/transcriber.cpp
    src/metronome.cpp
    src/evaluator.cpp
    src/chord_analyzer.cpp
    src/strum_direction.cpp
    src/plugin_slot.cpp)

target_include_directories(gt_core PUBLIC include src)

target_compile_definitions(gt_core
    PUBLIC
        GT_ENGINE_VERSION="${PROJECT_VERSION}"
        JUCE_GLOBAL_MODULE_SETTINGS_INCLUDED=1
        JUCE_STANDALONE_APPLICATION=0
        JUCE_USE_CURL=0
        JUCE_WEB_BROWSER=0
        JUCE_ASIO=1
        JUCE_WASAPI=1
        JUCE_DIRECTSOUND=0
        JUCE_PLUGINHOST_VST3=1
        JUCE_PLUGINHOST_VST=0
        JUCE_PLUGINHOST_AU=0
        JUCE_PLUGINHOST_LADSPA=0
        JUCE_PLUGINHOST_LV2=0)

target_include_directories(gt_core PRIVATE ${asiosdk_SOURCE_DIR}/common)

target_link_libraries(gt_core
    PRIVATE
        juce::juce_audio_devices
        juce::juce_audio_processors
        juce::juce_dsp
    PUBLIC
        juce::juce_recommended_config_flags
        juce::juce_recommended_warning_flags)

# JUCE module sources are compiled once, into gt_core; consumers only get its headers and flags.
target_include_directories(gt_core INTERFACE $<TARGET_PROPERTY:gt_core,INCLUDE_DIRECTORIES>)
target_compile_definitions(gt_core INTERFACE $<TARGET_PROPERTY:gt_core,COMPILE_DEFINITIONS>)

# --- gt_engine.dll: the C API ------------------------------------------------------------------
add_library(gt_engine SHARED
    src/gt_engine.cpp)

target_compile_definitions(gt_engine PRIVATE GT_ENGINE_BUILD=1)
target_link_libraries(gt_engine PRIVATE gt_core)

# --- tools -------------------------------------------------------------------------------------
# Regenerates assets/test-audio/synth (committed): cmake --build --preset x64-debug --target make_test_audio
add_executable(make_test_audio tools/make_test_audio.cpp)
target_include_directories(make_test_audio PRIVATE src)

# Diagnostic: loads a VST3 with a minimal JUCE host on the main thread (see tools/plugin_probe.cpp).
add_executable(plugin_probe tools/plugin_probe.cpp)
target_compile_definitions(plugin_probe PRIVATE
    JUCE_GLOBAL_MODULE_SETTINGS_INCLUDED=1 JUCE_STANDALONE_APPLICATION=0 JUCE_USE_CURL=0 JUCE_WEB_BROWSER=0
    JUCE_PLUGINHOST_VST3=1 JUCE_PLUGINHOST_VST=0 JUCE_PLUGINHOST_AU=0 JUCE_PLUGINHOST_LADSPA=0 JUCE_PLUGINHOST_LV2=0)
target_link_libraries(plugin_probe PRIVATE juce::juce_audio_processors juce::juce_recommended_config_flags)

# Diagnostic: plays a song's notes on a VST3 instrument, offline, into a WAV (see tools/render_instrument.cpp).
add_executable(render_instrument tools/render_instrument.cpp)
target_include_directories(render_instrument PRIVATE src)
target_compile_definitions(render_instrument PRIVATE
    JUCE_GLOBAL_MODULE_SETTINGS_INCLUDED=1 JUCE_STANDALONE_APPLICATION=0 JUCE_USE_CURL=0 JUCE_WEB_BROWSER=0
    JUCE_PLUGINHOST_VST3=1 JUCE_PLUGINHOST_VST=0 JUCE_PLUGINHOST_AU=0 JUCE_PLUGINHOST_LADSPA=0 JUCE_PLUGINHOST_LV2=0)
target_link_libraries(render_instrument PRIVATE juce::juce_audio_processors juce::juce_recommended_config_flags)

# Diagnostic: replays a guitar recording in wait mode, offline, and prints what the engine heard
# and judged (see tools/replay_wait.cpp).
add_executable(replay_wait tools/replay_wait.cpp)
target_include_directories(replay_wait PRIVATE src)
target_compile_definitions(replay_wait PRIVATE _CRT_SECURE_NO_WARNINGS)
target_link_libraries(replay_wait PRIVATE gt_core)

# Lot 17: replays one session of a contributor bundle and compares its verdicts with the live ones
# (see tools/replay_session.cpp).
add_executable(replay_session tools/replay_session.cpp)
target_include_directories(replay_session PRIVATE src)
target_compile_definitions(replay_session PRIVATE _CRT_SECURE_NO_WARNINGS)
target_link_libraries(replay_session PRIVATE gt_core)

# --- tests -------------------------------------------------------------------------------------
enable_testing()

add_executable(gt_engine_tests
    tests/version_tests.cpp
    tests/level_meter_tests.cpp
    tests/event_queue_tests.cpp
    tests/audio_callback_tests.cpp
    tests/api_tests.cpp
    tests/note_detector_tests.cpp
    tests/transport_tests.cpp
    tests/analysis_tests.cpp
    tests/guide_tests.cpp
    tests/announcer_tests.cpp
    tests/transcriber_tests.cpp
    tests/metronome_tests.cpp
    tests/evaluator_tests.cpp
    tests/wait_mode_real_tests.cpp
    tests/first_note_tests.cpp
    tests/chord_tests.cpp
    tests/strum_tests.cpp
    tests/plugin_tests.cpp)

target_link_libraries(gt_engine_tests PRIVATE gt_engine gt_core Catch2::Catch2WithMain)
target_compile_definitions(gt_engine_tests PRIVATE
    _CRT_SECURE_NO_WARNINGS
    GT_ENGINE_TEST_EXPECTED_VERSION="${PROJECT_VERSION}"
    GT_TEST_AUDIO_DIR="${CMAKE_CURRENT_SOURCE_DIR}/../assets/test-audio")

list(APPEND CMAKE_MODULE_PATH ${catch2_SOURCE_DIR}/extras)
include(Catch)
catch_discover_tests(gt_engine_tests DISCOVERY_MODE PRE_TEST)
