// spike_main.cpp — ISS-077 phase 1: the risk-killing spike.
//
// A minimal single-threaded offline CLAP host: loads a .clap plugin (Surge XT by
// default), instantiates its instrument, plays a short hard-coded sequence — two
// overlapping notes, with a per-note pressure ramp on the first — and renders the
// audio to a 32-bit-float stereo WAV. Success = the WAV exists and is not silent.
//
// Deliberately NOT the product shim (that is ZyClapHost.dll with the format-neutral
// C ABI, per ruling D238). This program exists to prove: toolchain, .clap load,
// entry/factory/instantiate, activate/process lifecycle, event delivery, audio out.
//
// Build: native/ClapHost/build-spike.ps1
// Run:   spike.exe [path-to-plugin.clap] [out.wav]

#define WIN32_LEAN_AND_MEAN // keeps winsock out, whose in_addr macros (s_host, ...) collide
#define NOMINMAX
#include <windows.h>

#include <algorithm>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <cmath>
#include <string>
#include <vector>

#include "../third_party/clap/clap.h"

// ---------------------------------------------------------------- host callbacks

static void HostLog(const clap_host_t*, clap_log_severity severity, const char* msg)
{
    std::printf("[plugin log %d] %s\n", (int)severity, msg);
}

static const clap_host_log_t s_hostLog = { HostLog };

static const void* HostGetExtension(const clap_host_t*, const char* id)
{
    if (std::strcmp(id, CLAP_EXT_LOG) == 0)
        return &s_hostLog;
    return nullptr; // everything else: not provided; a well-behaved plugin copes
}

static void HostRequestRestart(const clap_host_t*) {}
static void HostRequestProcess(const clap_host_t*) {}
static void HostRequestCallback(const clap_host_t*) {}

static const clap_host_t g_host = {
    CLAP_VERSION_INIT,
    nullptr,
    "Zylafaun CLAP Spike",
    "Zylafaun",
    "https://example.invalid",
    "0.1",
    HostGetExtension,
    HostRequestRestart,
    HostRequestProcess,
    HostRequestCallback,
};

// ---------------------------------------------------------------- event plumbing

// One block's input events. Each entry is a union of the concrete event structs we
// send; every concrete struct begins with clap_event_header_t, so &u.header is the
// pointer the plugin reads.
union EventUnion {
    clap_event_header_t          header;
    clap_event_note_t            note;
    clap_event_note_expression_t expr;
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
    return true; // spike discards plugin-emitted events
}

// The sequence, in absolute sample positions (filled in main once the rate is known).
struct SeqEvent {
    int64_t    sampleTime;
    EventUnion u; // header.time is rewritten per block
};

static EventUnion MakeNote(uint16_t type, int32_t noteId, int16_t channel, int16_t key, double velocity)
{
    EventUnion u{};
    u.note.header.size     = sizeof(clap_event_note_t);
    u.note.header.time     = 0;
    u.note.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
    u.note.header.type     = type;
    u.note.header.flags    = 0;
    u.note.note_id         = noteId;
    u.note.port_index      = 0;
    u.note.channel         = channel;
    u.note.key             = key;
    u.note.velocity        = velocity;
    return u;
}

static EventUnion MakePressure(int32_t noteId, int16_t channel, int16_t key, double value01)
{
    EventUnion u{};
    u.expr.header.size     = sizeof(clap_event_note_expression_t);
    u.expr.header.time     = 0;
    u.expr.header.space_id = CLAP_CORE_EVENT_SPACE_ID;
    u.expr.header.type     = CLAP_EVENT_NOTE_EXPRESSION;
    u.expr.header.flags    = 0;
    u.expr.expression_id   = CLAP_NOTE_EXPRESSION_PRESSURE;
    u.expr.note_id         = noteId;
    u.expr.port_index      = 0;
    u.expr.channel         = channel;
    u.expr.key             = key;
    u.expr.value           = value01;
    return u;
}

// ---------------------------------------------------------------- WAV out (float32)

static bool WriteWavFloat32Stereo(const char* path, const std::vector<float>& interleaved,
                                  uint32_t sampleRate)
{
    std::FILE* f = nullptr;
    if (fopen_s(&f, path, "wb") != 0 || !f)
        return false;

    const uint32_t dataBytes   = (uint32_t)(interleaved.size() * sizeof(float));
    const uint16_t channels    = 2;
    const uint16_t bits        = 32;
    const uint32_t byteRate    = sampleRate * channels * (bits / 8);
    const uint16_t blockAlign  = channels * (bits / 8);
    const uint32_t riffSize    = 4 + (8 + 16) + (8 + dataBytes);

    auto w32 = [&](uint32_t v) { std::fwrite(&v, 4, 1, f); };
    auto w16 = [&](uint16_t v) { std::fwrite(&v, 2, 1, f); };

    std::fwrite("RIFF", 1, 4, f); w32(riffSize); std::fwrite("WAVE", 1, 4, f);
    std::fwrite("fmt ", 1, 4, f); w32(16);
    w16(3 /* IEEE float */); w16(channels); w32(sampleRate); w32(byteRate);
    w16(blockAlign); w16(bits);
    std::fwrite("data", 1, 4, f); w32(dataBytes);
    std::fwrite(interleaved.data(), 1, dataBytes, f);
    std::fclose(f);
    return true;
}

// ---------------------------------------------------------------- main

int main(int argc, char** argv)
{
    const char* defaultPlugin =
        "C:\\Program Files\\Common Files\\CLAP\\Surge Synth Team\\Surge XT.clap";
    const std::string pluginPath = argc > 1 ? argv[1] : defaultPlugin;
    const std::string outPath    = argc > 2 ? argv[2] : "spike-out.wav";

    // 1. Load the .clap (a plain DLL with one exported symbol, clap_entry).
    std::wstring widePath(pluginPath.begin(), pluginPath.end()); // paths are ASCII here
    HMODULE mod = LoadLibraryW(widePath.c_str());
    if (!mod) { std::printf("FAIL LoadLibrary (%lu): %s\n", GetLastError(), pluginPath.c_str()); return 1; }

    auto* entry = (const clap_plugin_entry_t*)GetProcAddress(mod, "clap_entry");
    if (!entry) { std::printf("FAIL no clap_entry export\n"); return 1; }
    std::printf("clap_entry found, CLAP version %d.%d.%d\n",
                entry->clap_version.major, entry->clap_version.minor, entry->clap_version.revision);

    if (!entry->init(pluginPath.c_str())) { std::printf("FAIL entry->init\n"); return 1; }

    // 2. Factory: list plugins, pick the instrument.
    auto* factory = (const clap_plugin_factory_t*)entry->get_factory(CLAP_PLUGIN_FACTORY_ID);
    if (!factory) { std::printf("FAIL no plugin factory\n"); return 1; }

    const uint32_t count = factory->get_plugin_count(factory);
    const clap_plugin_descriptor_t* chosen = nullptr;
    for (uint32_t i = 0; i < count; ++i)
    {
        const clap_plugin_descriptor_t* d = factory->get_plugin_descriptor(factory, i);
        bool isInstrument = false;
        for (const char* const* ft = d->features; ft && *ft; ++ft)
            if (std::strcmp(*ft, CLAP_PLUGIN_FEATURE_INSTRUMENT) == 0) isInstrument = true;
        std::printf("  plugin %u: %s (%s)%s\n", i, d->name, d->id, isInstrument ? " [instrument]" : "");
        if (isInstrument && !chosen) chosen = d;
    }
    if (!chosen && count > 0) chosen = factory->get_plugin_descriptor(factory, 0);
    if (!chosen) { std::printf("FAIL factory lists no plugins\n"); return 1; }
    std::printf("using: %s\n", chosen->name);

    // 3. Instantiate + lifecycle.
    const clap_plugin_t* plugin = factory->create_plugin(factory, &g_host, chosen->id);
    if (!plugin) { std::printf("FAIL create_plugin\n"); return 1; }
    if (!plugin->init(plugin)) { std::printf("FAIL plugin->init\n"); return 1; }

    // Audio port shape, from the plugin's own declaration.
    auto* ports = (const clap_plugin_audio_ports_t*)plugin->get_extension(plugin, CLAP_EXT_AUDIO_PORTS);
    uint32_t inPorts = 0, outPorts = 1, outChannels = 2;
    std::vector<uint32_t> inChan;
    if (ports)
    {
        inPorts  = ports->count(plugin, true);
        outPorts = ports->count(plugin, false);
        clap_audio_port_info_t info{};
        if (outPorts > 0 && ports->get(plugin, 0, false, &info)) outChannels = info.channel_count;
        for (uint32_t i = 0; i < inPorts; ++i)
            inChan.push_back(ports->get(plugin, i, true, &info) ? info.channel_count : 2);
        std::printf("audio ports: %u in, %u out (out0 channels: %u)\n", inPorts, outPorts, outChannels);
    }

    const uint32_t sampleRate = 48000;
    const uint32_t blockSize  = 512;
    if (!plugin->activate(plugin, (double)sampleRate, 32, blockSize)) { std::printf("FAIL activate\n"); return 1; }
    if (!plugin->start_processing(plugin)) { std::printf("FAIL start_processing\n"); return 1; }

    // 4. The hard-coded sequence. Note 1 (C4) carries a pressure ramp 0 -> 1 over its
    //    whole sounding length; note 2 (E4) overlaps it, no pressure. note_id is a
    //    per-note serial so same-key restrikes stay distinguishable (D238 record).
    auto sec = [&](double s) { return (int64_t)(s * sampleRate); };
    std::vector<SeqEvent> seq;
    seq.push_back({ sec(0.25), MakeNote(CLAP_EVENT_NOTE_ON,  1, 0, 60, 0.8) });
    seq.push_back({ sec(1.00), MakeNote(CLAP_EVENT_NOTE_ON,  2, 0, 64, 0.8) });
    seq.push_back({ sec(2.25), MakeNote(CLAP_EVENT_NOTE_OFF, 1, 0, 60, 0.0) });
    seq.push_back({ sec(2.50), MakeNote(CLAP_EVENT_NOTE_OFF, 2, 0, 64, 0.0) });
    for (double t = 0.25; t < 2.25; t += 0.010) // pressure ramp, one event per 10 ms
        seq.push_back({ sec(t), MakePressure(1, 0, 60, (t - 0.25) / 2.0) });

    const int64_t totalFrames = sec(3.5);

    // 5. Buffers. Outputs per the declared shape; inputs (Surge XT declares audio in
    //    for its effects path) get silent buffers of the declared widths.
    std::vector<std::vector<float>> outBuf(outChannels, std::vector<float>(blockSize, 0.0f));
    std::vector<float*> outPtrs;
    for (auto& b : outBuf) outPtrs.push_back(b.data());
    clap_audio_buffer_t audioOut{};
    audioOut.data32        = outPtrs.data();
    audioOut.channel_count = outChannels;

    std::vector<std::vector<std::vector<float>>> inBuf;   // [port][channel][frame]
    std::vector<std::vector<float*>>             inPtrs;  // [port][channel]
    std::vector<clap_audio_buffer_t>             audioIn;
    for (uint32_t p = 0; p < inPorts; ++p)
    {
        inBuf.emplace_back();
        inPtrs.emplace_back();
        for (uint32_t c = 0; c < inChan[p]; ++c)
        {
            inBuf[p].emplace_back(blockSize, 0.0f);
            inPtrs[p].push_back(inBuf[p][c].data());
        }
        clap_audio_buffer_t b{};
        b.data32        = inPtrs[p].data();
        b.channel_count = inChan[p];
        audioIn.push_back(b);
    }

    // 6. Render loop.
    std::vector<float>      wav;                 // interleaved stereo
    std::vector<EventUnion> blockEvents;
    clap_input_events_t  inEvents  = { &blockEvents, InEventsSize, InEventsGet };
    clap_output_events_t outEvents = { nullptr, OutEventsTryPush };
    size_t nextEvent = 0;
    float  peak      = 0.0f;

    // seq is time-ordered by construction except the pressure ramp appended after the
    // note events; sort by time, order of equal times preserved via stable_sort index.
    std::vector<size_t> order(seq.size());
    for (size_t i = 0; i < order.size(); ++i) order[i] = i;
    std::stable_sort(order.begin(), order.end(),
                     [&](size_t a, size_t b) { return seq[a].sampleTime < seq[b].sampleTime; });

    for (int64_t frame = 0; frame < totalFrames; frame += blockSize)
    {
        const uint32_t frames = (uint32_t)((totalFrames - frame) < blockSize ? (totalFrames - frame) : blockSize);

        blockEvents.clear();
        while (nextEvent < order.size() && seq[order[nextEvent]].sampleTime < frame + frames)
        {
            EventUnion u  = seq[order[nextEvent]].u;
            u.header.time = (uint32_t)(seq[order[nextEvent]].sampleTime - frame);
            blockEvents.push_back(u);
            ++nextEvent;
        }
        for (auto& b : outBuf) std::memset(b.data(), 0, frames * sizeof(float));

        clap_process_t proc{};
        proc.steady_time         = frame;
        proc.frames_count        = frames;
        proc.transport           = nullptr; // free-running
        proc.audio_inputs        = audioIn.empty() ? nullptr : audioIn.data();
        proc.audio_inputs_count  = (uint32_t)audioIn.size();
        proc.audio_outputs       = &audioOut;
        proc.audio_outputs_count = 1;
        proc.in_events           = &inEvents;
        proc.out_events          = &outEvents;

        const clap_process_status st = plugin->process(plugin, &proc);
        if (st == CLAP_PROCESS_ERROR) { std::printf("FAIL process() at frame %lld\n", (long long)frame); return 1; }

        for (uint32_t i = 0; i < frames; ++i)
        {
            const float l = outBuf[0][i];
            const float r = outChannels > 1 ? outBuf[1][i] : l;
            wav.push_back(l);
            wav.push_back(r);
            const float m = std::fabs(l) > std::fabs(r) ? std::fabs(l) : std::fabs(r);
            if (m > peak) peak = m;
        }
    }

    // 7. Teardown.
    plugin->stop_processing(plugin);
    plugin->deactivate(plugin);
    plugin->destroy(plugin);
    entry->deinit();
    FreeLibrary(mod);

    // 8. Result.
    if (!WriteWavFloat32Stereo(outPath.c_str(), wav, sampleRate))
    { std::printf("FAIL writing %s\n", outPath.c_str()); return 1; }

    std::printf("rendered %lld frames, peak %.4f -> %s\n", (long long)totalFrames, peak, outPath.c_str());
    if (peak < 0.001f) { std::printf("FAIL output is silent\n"); return 1; }
    std::printf("SPIKE OK\n");
    return 0;
}
