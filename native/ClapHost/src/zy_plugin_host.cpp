// zy_plugin_host.cpp — the exports of ZyClapHost.dll: the format-neutral C ABI of
// zy_plugin_host_abi.h (ruling D238), passed on to the backend of the plugin's format.
// The file's ending names the format: .vst3 is VST3, anything else is taken as CLAP.
//
// Build: native/ClapHost/build-dll.ps1 -> lib/ClapHost/ZyClapHost.dll

#define ZY_PLUGIN_HOST_EXPORTS
#include <cstdarg>
#include <cstdio>
#include <cstring>

#include "zy_plugin_backend.h"

static ZyHostLogFn g_logFn = nullptr;

void Log(const char* fmt, ...)
{
    if (!g_logFn) return;
    char line[512];
    va_list args;
    va_start(args, fmt);
    _vsnprintf_s(line, sizeof line, _TRUNCATE, fmt, args);
    va_end(args);
    g_logFn(line);
}

// What the caller's handle points to.
struct HostedPlugin {
    const PluginBackend* backend;
    void*                instance;
};

static const PluginBackend* BackendFor(const char* path)
{
    const size_t length = std::strlen(path);
    return length >= 5 && _stricmp(path + length - 5, ".vst3") == 0 ? &g_vst3Backend : &g_clapBackend;
}

extern "C" {

ZY_API void ZyPluginHost_SetLogCallback(ZyHostLogFn callback)
{
    g_logFn = callback;
}

ZY_API int32_t ZyPluginHost_LoadPlugin(const char* utf8Path, void** outHandle)
{
    if (!utf8Path || !outHandle) return ZY_E_BAD_ARGUMENT;
    *outHandle = nullptr;
    const PluginBackend* backend = BackendFor(utf8Path);
    void* instance = nullptr;
    const int32_t status = backend->LoadPlugin(utf8Path, &instance);
    if (status == ZY_OK) *outHandle = new HostedPlugin{ backend, instance };
    return status;
}

ZY_API int32_t ZyPluginHost_Initialize(void* handle, double sampleRate, uint32_t maxBlockFrames)
{
    auto* p = static_cast<HostedPlugin*>(handle);
    return p ? p->backend->Initialize(p->instance, sampleRate, maxBlockFrames) : ZY_E_BAD_ARGUMENT;
}

ZY_API int32_t ZyPluginHost_LoadPresetFile(void* handle, const char* utf8PresetPath)
{
    auto* p = static_cast<HostedPlugin*>(handle);
    return p ? p->backend->LoadPresetFile(p->instance, utf8PresetPath) : ZY_E_BAD_ARGUMENT;
}

ZY_API int32_t ZyPluginHost_ProcessBlock(void* handle, const ZyHostEvent* eventArray,
                                         int32_t eventCount, float* outLeft,
                                         float* outRight, uint32_t frameCount)
{
    auto* p = static_cast<HostedPlugin*>(handle);
    return p ? p->backend->ProcessBlock(p->instance, eventArray, eventCount, outLeft, outRight, frameCount)
             : ZY_E_BAD_ARGUMENT;
}

ZY_API void ZyPluginHost_Destroy(void* handle)
{
    auto* p = static_cast<HostedPlugin*>(handle);
    if (!p) return;
    p->backend->Destroy(p->instance);
    delete p;
}

ZY_API int32_t ZyPluginHost_GetLastError(void* handle, char* utf8Buffer, int32_t bufferLen)
{
    auto* p = static_cast<HostedPlugin*>(handle);
    return p ? p->backend->GetLastError(p->instance, utf8Buffer, bufferLen) : 0;
}

} // extern "C"
