// zy_clap_host.cpp — the CLAP backend of ZyClapHost.dll, behind the format-neutral
// C ABI declared in zy_plugin_host_abi.h (ruling D238, ISS-077).
//
// Single-threaded offline host. Loads one .clap library per handle, instantiates
// its instrument, and renders blocks fed to it by the C# side. All CLAP knowledge
// lives in this file; nothing CLAP-shaped leaks through the ABI. The exported
// functions stand in zy_plugin_host.cpp, the VST3 backend in zy_vst3_host.cpp.
//
// Build: native/ClapHost/build-dll.ps1 -> lib/ClapHost/ZyClapHost.dll

#define WIN32_LEAN_AND_MEAN // winsock's in_addr macros (s_host, ...) poison names
#define NOMINMAX
#include <windows.h>

#include <algorithm>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>

#include "zy_plugin_backend.h"
#include "../third_party/clap/clap.h"

// ---------------------------------------------------------------- host callbacks

static void HostLog(const clap_host_t*, clap_log_severity severity, const char* msg)
{
    Log("plugin[%d]: %s", (int)severity, msg);
}

static const clap_host_log_t g_hostLogExt = { HostLog };

// Host side of the preset-load extension: the plugin reports load failure and
// success through these. host_data is the owning Instance (set in LoadPlugin), so
// the error text lands on that handle's lastError; declared before Instance, so the
// bodies sit after it.
static void HostPresetOnError(const clap_host_t* host, uint32_t, const char* location,
                              const char*, int32_t osError, const char* msg);
static void HostPresetLoaded(const clap_host_t*, uint32_t, const char* location, const char*);

static const clap_host_preset_load_t g_hostPresetLoadExt = { HostPresetOnError, HostPresetLoaded };

static const void* HostGetExtension(const clap_host_t*, const char* id)
{
    if (std::strcmp(id, CLAP_EXT_LOG) == 0)
        return &g_hostLogExt;
    if (std::strcmp(id, CLAP_EXT_PRESET_LOAD) == 0 ||
        std::strcmp(id, CLAP_EXT_PRESET_LOAD_COMPAT) == 0)
        return &g_hostPresetLoadExt;
    return nullptr;
}

static void HostRequestRestart(const clap_host_t*) {}
static void HostRequestProcess(const clap_host_t*) {}
static void HostRequestCallback(const clap_host_t*) {}

static const clap_host_t g_host = {
    CLAP_VERSION_INIT,
    nullptr,
    "Zylafaun",
    "Zylafaun",
    "https://example.invalid",
    "1.0",
    HostGetExtension,
    HostRequestRestart,
    HostRequestProcess,
    HostRequestCallback,
};

// ---------------------------------------------------------------- event plumbing

union EventUnion {
    clap_event_header_t          header;
    clap_event_note_t            note;
    clap_event_note_expression_t expr;
    clap_event_midi_t            midi;
};

static uint32_t InEventsSize(const clap_input_events_t* list)
{
    auto* v = static_cast<const std::vector<EventUnion>*>(list->ctx);
    return (uint32_t)v->size();
}

static const clap_event_header_t* InEventsGet(const clap_input_events_t* list, uint32_t i)
{
    auto* v = static_cast<const std::vector<EventUnion>*>(list->ctx);
    return &(*v)[i].header;
}

static bool OutEventsTryPush(const clap_output_events_t*, const clap_event_header_t*)
{
    return true; // plugin-emitted events are discarded
}

// ---------------------------------------------------------------- the instance

struct Instance {
    clap_host_t                    host{};  // per-instance copy; host_data = this
    HMODULE                        mod    = nullptr;
    const clap_plugin_entry_t*     entry  = nullptr;
    const clap_plugin_t*           plugin = nullptr;
    bool                           entryInited = false;
    bool                           activated   = false;
    bool                           processing  = false;
    uint32_t                       maxBlock    = 0;
    int64_t                        steadyTime  = 0;
    std::string                    lastError;

    // Audio buffers for every port the plugin declares; allocated in Initialize,
    // pointer-stable afterwards (nothing below reallocates during processing).
    std::vector<std::vector<std::vector<float>>> inSamples, outSamples; // [port][ch][frame]
    std::vector<std::vector<float*>>             inChanPtrs, outChanPtrs;
    std::vector<clap_audio_buffer_t>             inBufs, outBufs;
    uint32_t                                     mainOutChannels = 0;

    std::vector<EventUnion> blockEvents;
    clap_input_events_t     inEvents  = { &blockEvents, InEventsSize, InEventsGet };
    clap_output_events_t    outEvents = { nullptr, OutEventsTryPush };
};

static int32_t Fail(Instance* inst, int32_t code, const char* text)
{
    if (inst) inst->lastError = text;
    Log("ERROR %d: %s", code, text);
    return code;
}

static void HostPresetOnError(const clap_host_t* host, uint32_t, const char* location,
                              const char*, int32_t osError, const char* msg)
{
    char text[512];
    _snprintf_s(text, sizeof text, _TRUNCATE, "preset load failed (%s): %s (os error %d)",
                location ? location : "?", msg ? msg : "no message", osError);
    auto* inst = host ? static_cast<Instance*>(host->host_data) : nullptr;
    if (inst) inst->lastError = text;
    Log("%s", text);
}

static void HostPresetLoaded(const clap_host_t*, uint32_t, const char* location, const char*)
{
    Log("preset loaded: %s", location ? location : "?");
}

// ---------------------------------------------------------------- the backend's functions

static void Clap_Destroy(void* handle);

static int32_t Clap_LoadPlugin(const char* utf8Path, void** outHandle)
{
    if (!utf8Path || !outHandle) return ZY_E_BAD_ARGUMENT;
    *outHandle = nullptr;

    auto inst = new Instance();
    inst->host = g_host;
    inst->host.host_data = inst;

    const int wideLen = MultiByteToWideChar(CP_UTF8, 0, utf8Path, -1, nullptr, 0);
    std::wstring widePath(wideLen, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, utf8Path, -1, widePath.data(), wideLen);

    inst->mod = LoadLibraryW(widePath.c_str());
    if (!inst->mod)
    {
        const DWORD err = GetLastError();
        char text[512];
        _snprintf_s(text, sizeof text, _TRUNCATE,
                    "plugin library would not load (Windows error %lu): %s", err, utf8Path);
        int32_t code = Fail(inst, ZY_E_LOAD_FAILED, text);
        delete inst;
        return code;
    }

    inst->entry = (const clap_plugin_entry_t*)GetProcAddress(inst->mod, "clap_entry");
    if (!inst->entry)
    {
        int32_t code = Fail(inst, ZY_E_LOAD_FAILED, "library exports no plugin entry point");
        FreeLibrary(inst->mod);
        delete inst;
        return code;
    }

    if (!inst->entry->init(utf8Path))
    {
        int32_t code = Fail(inst, ZY_E_LOAD_FAILED, "plugin entry init refused");
        FreeLibrary(inst->mod);
        delete inst;
        return code;
    }
    inst->entryInited = true;

    auto* factory = (const clap_plugin_factory_t*)inst->entry->get_factory(CLAP_PLUGIN_FACTORY_ID);
    if (!factory)
    {
        int32_t code = Fail(inst, ZY_E_NO_INSTRUMENT, "library has no plugin factory");
        Clap_Destroy(inst);
        return code;
    }

    const uint32_t count = factory->get_plugin_count(factory);
    const clap_plugin_descriptor_t* chosen = nullptr;
    for (uint32_t i = 0; i < count; ++i)
    {
        const clap_plugin_descriptor_t* d = factory->get_plugin_descriptor(factory, i);
        for (const char* const* ft = d->features; ft && *ft; ++ft)
            if (std::strcmp(*ft, CLAP_PLUGIN_FEATURE_INSTRUMENT) == 0 && !chosen)
                chosen = d;
    }
    if (!chosen && count > 0)
    {
        chosen = factory->get_plugin_descriptor(factory, 0);
        Log("no descriptor is marked instrument; taking the first (%s)", chosen->name);
    }
    if (!chosen)
    {
        int32_t code = Fail(inst, ZY_E_NO_INSTRUMENT, "plugin factory lists no plugins");
        Clap_Destroy(inst);
        return code;
    }
    Log("loading instrument: %s (%s)", chosen->name, chosen->id);

    inst->plugin = factory->create_plugin(factory, &inst->host, chosen->id);
    if (!inst->plugin)
    {
        int32_t code = Fail(inst, ZY_E_PLUGIN_REJECTED, "create_plugin returned nothing");
        Clap_Destroy(inst);
        return code;
    }
    if (!inst->plugin->init(inst->plugin))
    {
        int32_t code = Fail(inst, ZY_E_PLUGIN_REJECTED, "plugin init refused");
        Clap_Destroy(inst);
        return code;
    }

    *outHandle = inst;
    return ZY_OK;
}

static int32_t Clap_Initialize(void* handle, double sampleRate, uint32_t maxBlockFrames)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !inst->plugin || sampleRate <= 0 || maxBlockFrames == 0)
        return ZY_E_BAD_ARGUMENT;
    if (inst->activated)
        return Fail(inst, ZY_E_BAD_ARGUMENT, "Initialize called twice");

    inst->maxBlock = maxBlockFrames;

    // Allocate every audio port the plugin declares (inputs get permanent silence).
    uint32_t inPorts = 0, outPorts = 0;
    auto* ports = (const clap_plugin_audio_ports_t*)
        inst->plugin->get_extension(inst->plugin, CLAP_EXT_AUDIO_PORTS);
    if (ports)
    {
        inPorts  = ports->count(inst->plugin, true);
        outPorts = ports->count(inst->plugin, false);
    }
    if (outPorts == 0) outPorts = 1; // no declaration: assume one stereo out

    auto allocatePorts = [&](bool isInput, uint32_t portCount,
                             std::vector<std::vector<std::vector<float>>>& samples,
                             std::vector<std::vector<float*>>& chanPtrs,
                             std::vector<clap_audio_buffer_t>& bufs)
    {
        samples.resize(portCount);
        chanPtrs.resize(portCount);
        bufs.resize(portCount);
        for (uint32_t p = 0; p < portCount; ++p)
        {
            uint32_t channels = 2;
            clap_audio_port_info_t info{};
            if (ports && ports->get(inst->plugin, p, isInput, &info))
                channels = info.channel_count;
            samples[p].resize(channels);
            chanPtrs[p].resize(channels);
            for (uint32_t c = 0; c < channels; ++c)
            {
                samples[p][c].assign(maxBlockFrames, 0.0f);
                chanPtrs[p][c] = samples[p][c].data();
            }
            clap_audio_buffer_t b{};
            b.data32        = chanPtrs[p].data();
            b.channel_count = channels;
            bufs[p] = b;
        }
    };
    allocatePorts(true,  inPorts,  inst->inSamples,  inst->inChanPtrs,  inst->inBufs);
    allocatePorts(false, outPorts, inst->outSamples, inst->outChanPtrs, inst->outBufs);
    inst->mainOutChannels = inst->outBufs[0].channel_count;
    Log("audio ports: %u in, %u out (main out: %u channels), rate %.0f, block %u",
        inPorts, outPorts, inst->mainOutChannels, sampleRate, maxBlockFrames);

    if (!inst->plugin->activate(inst->plugin, sampleRate, 1, maxBlockFrames))
        return Fail(inst, ZY_E_PLUGIN_REJECTED, "plugin refused activate");
    inst->activated = true;

    if (!inst->plugin->start_processing(inst->plugin))
        return Fail(inst, ZY_E_PLUGIN_REJECTED, "plugin refused start_processing");
    inst->processing = true;

    return ZY_OK;
}

static int32_t Clap_LoadPresetFile(void* handle, const char* utf8PresetPath)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !inst->plugin || !utf8PresetPath)
        return ZY_E_BAD_ARGUMENT;

    auto* presetExt = (const clap_plugin_preset_load_t*)
        inst->plugin->get_extension(inst->plugin, CLAP_EXT_PRESET_LOAD);
    if (!presetExt)
        presetExt = (const clap_plugin_preset_load_t*)
            inst->plugin->get_extension(inst->plugin, CLAP_EXT_PRESET_LOAD_COMPAT);
    if (!presetExt || !presetExt->from_location)
        return Fail(inst, ZY_E_NO_PRESET_SUPPORT,
                    "the plugin offers no preset-file loading");

    if (!presetExt->from_location(inst->plugin, CLAP_PRESET_DISCOVERY_LOCATION_FILE,
                                  utf8PresetPath, nullptr))
    {
        // on_error may already have written a more specific text to lastError.
        if (inst->lastError.empty())
            inst->lastError = "the plugin refused the preset file";
        Log("ERROR %d: preset refused: %s", ZY_E_PRESET_REJECTED, utf8PresetPath);
        return ZY_E_PRESET_REJECTED;
    }
    return ZY_OK;
}

static int32_t Clap_ProcessBlock(void* handle, const ZyHostEvent* eventArray,
                                         int32_t eventCount, float* outLeft,
                                         float* outRight, uint32_t frameCount)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !outLeft || !outRight || frameCount == 0 ||
        (eventCount > 0 && !eventArray) || eventCount < 0)
        return ZY_E_BAD_ARGUMENT;
    if (!inst->processing)
        return Fail(inst, ZY_E_NOT_INITIALIZED, "ProcessBlock before Initialize");
    if (frameCount > inst->maxBlock)
        return Fail(inst, ZY_E_BAD_ARGUMENT, "frameCount exceeds maxBlockFrames");

    // Translate the flat records into CLAP events, clamped into the block and
    // ordered by offset (CLAP requires sorted input events).
    inst->blockEvents.clear();
    for (int32_t i = 0; i < eventCount; ++i)
    {
        const ZyHostEvent& e = eventArray[i];
        const uint32_t offset =
            e.sampleOffset < 0 ? 0
            : e.sampleOffset >= (int32_t)frameCount ? frameCount - 1
            : (uint32_t)e.sampleOffset;

        EventUnion u{};
        switch (e.type)
        {
        case ZY_EVENT_NOTE_ON:
        case ZY_EVENT_NOTE_OFF:
            u.note.header.size     = sizeof(clap_event_note_t);
            u.note.header.time     = offset;
            u.note.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
            u.note.header.type     = (uint16_t)(e.type == ZY_EVENT_NOTE_ON
                                                    ? CLAP_EVENT_NOTE_ON
                                                    : CLAP_EVENT_NOTE_OFF);
            u.note.note_id         = e.noteId;
            u.note.port_index      = 0;
            u.note.channel         = e.channel;
            u.note.key             = e.pitch;
            u.note.velocity        = e.type == ZY_EVENT_NOTE_ON ? e.value : 0.0;
            break;
        case ZY_EVENT_PRESSURE:
            u.expr.header.size     = sizeof(clap_event_note_expression_t);
            u.expr.header.time     = offset;
            u.expr.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
            u.expr.header.type     = CLAP_EVENT_NOTE_EXPRESSION;
            u.expr.expression_id   = CLAP_NOTE_EXPRESSION_PRESSURE;
            u.expr.note_id         = e.noteId;
            u.expr.port_index      = 0;
            u.expr.channel         = e.channel;
            u.expr.key             = e.pitch;
            u.expr.value           = e.value;
            break;
        case ZY_EVENT_CHANNEL_PRESSURE:
        {
            // Delivered as the 2-byte MIDI channel-pressure message; CLAP has no
            // dedicated event for it. Plugins reading the "Channel AT" source see
            // this; the per-note expression above feeds "Poly AT" instead.
            const float clamped = e.value < 0.f ? 0.f : e.value > 1.f ? 1.f : e.value;
            u.midi.header.size     = sizeof(clap_event_midi_t);
            u.midi.header.time     = offset;
            u.midi.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
            u.midi.header.type     = CLAP_EVENT_MIDI;
            u.midi.port_index      = 0;
            u.midi.data[0]         = (uint8_t)(0xD0 | (e.channel & 0x0F));
            u.midi.data[1]         = (uint8_t)(clamped * 127.0f);
            u.midi.data[2]         = 0;
            break;
        }
        case ZY_EVENT_CONTROLLER:
        case ZY_EVENT_PROGRAM_CHANGE:
        {
            const float clamped = e.value < 0.f ? 0.f : e.value > 1.f ? 1.f : e.value;
            const bool program = e.type == ZY_EVENT_PROGRAM_CHANGE;
            u.midi.header.size     = sizeof(clap_event_midi_t);
            u.midi.header.time     = offset;
            u.midi.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
            u.midi.header.type     = CLAP_EVENT_MIDI;
            u.midi.port_index      = 0;
            u.midi.data[0]         = (uint8_t)((program ? 0xC0 : 0xB0) | (e.channel & 0x0F));
            u.midi.data[1]         = (uint8_t)(e.pitch & 0x7F);
            u.midi.data[2]         = program ? 0 : (uint8_t)(clamped * 127.0f + 0.5f);
            break;
        }
        default:
            return Fail(inst, ZY_E_BAD_ARGUMENT, "unknown event type code");
        }
        inst->blockEvents.push_back(u);
    }
    std::stable_sort(inst->blockEvents.begin(), inst->blockEvents.end(),
                     [](const EventUnion& a, const EventUnion& b)
                     { return a.header.time < b.header.time; });

    for (auto& port : inst->outSamples)
        for (auto& chan : port)
            std::memset(chan.data(), 0, frameCount * sizeof(float));

    clap_process_t proc{};
    proc.steady_time         = inst->steadyTime;
    proc.frames_count        = frameCount;
    proc.transport           = nullptr; // free-running
    proc.audio_inputs        = inst->inBufs.empty() ? nullptr : inst->inBufs.data();
    proc.audio_inputs_count  = (uint32_t)inst->inBufs.size();
    proc.audio_outputs       = inst->outBufs.data();
    proc.audio_outputs_count = (uint32_t)inst->outBufs.size();
    proc.in_events           = &inst->inEvents;
    proc.out_events          = &inst->outEvents;

    if (inst->plugin->process(inst->plugin, &proc) == CLAP_PROCESS_ERROR)
        return Fail(inst, ZY_E_PROCESS_FAILED, "plugin reported a processing error");
    inst->steadyTime += frameCount;

    const float* left  = inst->outSamples[0][0].data();
    const float* right = inst->mainOutChannels > 1 ? inst->outSamples[0][1].data() : left;
    std::memcpy(outLeft,  left,  frameCount * sizeof(float));
    std::memcpy(outRight, right, frameCount * sizeof(float));
    return ZY_OK;
}

static void Clap_Destroy(void* handle)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst) return;
    if (inst->plugin)
    {
        if (inst->processing) inst->plugin->stop_processing(inst->plugin);
        if (inst->activated)  inst->plugin->deactivate(inst->plugin);
        inst->plugin->destroy(inst->plugin);
    }
    if (inst->entry && inst->entryInited) inst->entry->deinit();
    if (inst->mod) FreeLibrary(inst->mod);
    delete inst;
}

static int32_t Clap_GetLastError(void* handle, char* utf8Buffer, int32_t bufferLen)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst) return 0;
    if (utf8Buffer && bufferLen > 0)
    {
        const int32_t n = (int32_t)inst->lastError.size() < bufferLen - 1
                              ? (int32_t)inst->lastError.size() : bufferLen - 1;
        std::memcpy(utf8Buffer, inst->lastError.data(), n);
        utf8Buffer[n] = '\0';
    }
    return (int32_t)inst->lastError.size();
}

const PluginBackend g_clapBackend = {
    Clap_LoadPlugin, Clap_Initialize, Clap_LoadPresetFile,
    Clap_ProcessBlock, Clap_Destroy, Clap_GetLastError,
};
