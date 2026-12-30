// zy_plugin_backend.h — what one plugin format gives the host DLL (rulings D238, D610).
//
// Each format has a file of its own that fills in this table: zy_clap_host.cpp for
// CLAP, zy_vst3_host.cpp for VST3. zy_plugin_host.cpp exports the format-neutral C ABI
// and passes each call to the table of the format the loaded file has. The functions
// mean what their namesakes in zy_plugin_host_abi.h mean; the handle here is the
// backend's own.

#pragma once
#include "zy_plugin_host_abi.h"

struct PluginBackend {
    int32_t (*LoadPlugin)(const char* utf8Path, void** outHandle);
    int32_t (*Initialize)(void* handle, double sampleRate, uint32_t maxBlockFrames);
    int32_t (*LoadPresetFile)(void* handle, const char* utf8PresetPath);
    int32_t (*ProcessBlock)(void* handle, const ZyHostEvent* eventArray, int32_t eventCount,
                            float* outLeft, float* outRight, uint32_t frameCount);
    void    (*Destroy)(void* handle);
    int32_t (*GetLastError)(void* handle, char* utf8Buffer, int32_t bufferLen);
};

extern const PluginBackend g_clapBackend;
extern const PluginBackend g_vst3Backend;

// One line to the log callback the C# side set; nothing when none is set.
void Log(const char* fmt, ...);
