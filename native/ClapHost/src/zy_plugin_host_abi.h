// zy_plugin_host_abi.h — the format-neutral C ABI of the native plugin host DLL.
//
// Ruling D238: nothing in these signatures names CLAP or any other plugin format.
// The C# side (Services/Playback/ClapPluginRenderer.cs) mirrors this file exactly;
// a change here is a change there in the same commit.
//
// Threading: every function is called from ONE thread at a time per handle. The
// handle is not thread-safe. All processing is offline (no realtime deadlines).
// No C++ exception ever crosses this boundary; failures return a status code and
// leave text readable via ZyPluginHost_GetLastError.

#pragma once
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#ifdef ZY_PLUGIN_HOST_EXPORTS
#define ZY_API __declspec(dllexport)
#else
#define ZY_API __declspec(dllimport)
#endif

// Status codes (int32 returns).
enum ZyHostStatus {
    ZY_OK                  = 0,
    ZY_E_BAD_ARGUMENT      = 1,
    ZY_E_LOAD_FAILED       = 2,  // library would not load / no plugin entry point
    ZY_E_NO_INSTRUMENT     = 3,  // library loaded but offers no instrument
    ZY_E_PLUGIN_REJECTED   = 4,  // the plugin refused init/activate/start
    ZY_E_NOT_INITIALIZED   = 5,  // ProcessBlock before Initialize
    ZY_E_PROCESS_FAILED    = 6,  // the plugin reported a processing error
    ZY_E_NO_PRESET_SUPPORT = 7,  // the plugin offers no preset-file loading
    ZY_E_PRESET_REJECTED   = 8,  // the plugin refused the preset file
};

// Event type codes for ZyHostEvent.type.
enum ZyHostEventType {
    ZY_EVENT_NOTE_ON          = 1,  // value = velocity, 0..1
    ZY_EVENT_NOTE_OFF         = 2,  // value ignored (sent as 0)
    ZY_EVENT_PRESSURE         = 3,  // PER-NOTE aftertouch, value 0..1
    ZY_EVENT_CHANNEL_PRESSURE = 4,  // aftertouch for the WHOLE channel, value 0..1;
                                    // noteId and pitch are ignored. One value for
                                    // every sounding note on the channel — the
                                    // per-note form above is the expressive one.
    ZY_EVENT_CONTROLLER       = 5,  // a MIDI controller of the channel: pitch = its number
                                    // (0..127), value 0..1; noteId is ignored
    ZY_EVENT_PROGRAM_CHANGE   = 6,  // pitch = the program (0..127); noteId and value are
                                    // ignored. A bank is chosen before it with
                                    // controllers 0 and 32.
};

// One event. ONE fixed-size record for all kinds; the value field is read per the
// type code (the fixed-record shape of ruling D238). 20 bytes, no padding: field
// offsets 0, 4, 8, 12, 14, 16.
//
// noteId is a per-note serial number assigned by the caller (unique per sounding
// note within a render). It is what lets two simultaneous notes of the SAME pitch
// on the SAME channel carry independent aftertouch. A PRESSURE event addresses the
// note whose NOTE_ON carried the same noteId.
//
// sampleOffset is relative to the START OF THE BLOCK being processed, 0-based,
// and must be < the block's frameCount. Events should be ordered by sampleOffset;
// the host re-sorts defensively.
#pragma pack(push, 4)
typedef struct ZyHostEvent {
    int32_t sampleOffset;
    int32_t type;      // a ZyHostEventType value
    int32_t noteId;
    int16_t channel;   // 0-based
    int16_t pitch;     // MIDI key number 0..127 (or as the type code says)
    float   value;     // meaning per type, 0..1
} ZyHostEvent;
#pragma pack(pop)

// Log callback: one text line per notable event. Global (not per handle); set it
// before LoadPlugin to see load-time lines. Pass NULL to silence. The pointer must
// stay valid until cleared — the C# side keeps its delegate rooted.
typedef void (*ZyHostLogFn)(const char* utf8Line);
ZY_API void    ZyPluginHost_SetLogCallback(ZyHostLogFn callback);

// Load the plugin library at utf8Path and instantiate its instrument.
// On success *outHandle is non-null and owns the instance until Destroy.
ZY_API int32_t ZyPluginHost_LoadPlugin(const char* utf8Path, void** outHandle);

// Prepare processing: sample rate, largest block the caller will ever pass.
// Allocates every audio port the plugin declares; must be called once before the
// first ProcessBlock.
ZY_API int32_t ZyPluginHost_Initialize(void* handle, double sampleRate,
                                       uint32_t maxBlockFrames);

// Load a preset file in the plugin's native format (for Surge XT: an .fxp patch).
// Call after LoadPlugin, before or after Initialize, but before the first
// ProcessBlock of the material the preset should sound. The seventh ABI function
// (D238 first amendment, his order 2026-08-25); the signature stays format-neutral.
ZY_API int32_t ZyPluginHost_LoadPresetFile(void* handle, const char* utf8PresetPath);

// Render one block of frameCount frames (<= maxBlockFrames), consuming eventCount
// events. outLeft/outRight are caller-owned float buffers of frameCount samples;
// they receive the plugin's MAIN stereo output (a mono main output is copied to
// both). eventArray may be NULL when eventCount is 0.
ZY_API int32_t ZyPluginHost_ProcessBlock(void* handle, const ZyHostEvent* eventArray,
                                         int32_t eventCount, float* outLeft,
                                         float* outRight, uint32_t frameCount);

// Stop processing and free everything the handle owns. The handle is invalid
// afterwards. Safe to call on a never-initialized handle.
ZY_API void    ZyPluginHost_Destroy(void* handle);

// Copy the text of the most recent failure on this handle (UTF-8, NUL-terminated,
// truncated to bufferLen). Returns the untruncated length.
ZY_API int32_t ZyPluginHost_GetLastError(void* handle, char* utf8Buffer,
                                         int32_t bufferLen);

#ifdef __cplusplus
} // extern "C"
#endif
