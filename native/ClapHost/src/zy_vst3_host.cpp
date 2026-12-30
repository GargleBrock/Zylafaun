// zy_vst3_host.cpp — the VST3 backend of ZyClapHost.dll, behind the format-neutral
// C ABI declared in zy_plugin_host_abi.h (rulings D238 and D610).
//
// Single-threaded offline host, as the CLAP backend is. Loads one .vst3 library per
// handle, instantiates its instrument, and renders blocks. All VST3 knowledge lives in
// this file. The interface definitions are Steinberg's, under the MIT licence:
// third_party/pluginterfaces.
//
// MIDI controllers reach a VST3 plugin as changes of parameters: the plugin names, for
// each channel and controller, the parameter that stands for it (IMidiMapping).
//
// Build: native/ClapHost/build-dll.ps1 -> lib/ClapHost/ZyClapHost.dll

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objbase.h>

#include <algorithm>
#include <cstdio>
#include <cstring>
#include <map>
#include <memory>
#include <string>
#include <vector>

#include "pluginterfaces/base/ibstream.h"
#include "pluginterfaces/base/ipluginbase.h"
#include "pluginterfaces/vst/ivstaudioprocessor.h"
#include "pluginterfaces/vst/ivstcomponent.h"
#include "pluginterfaces/vst/ivsteditcontroller.h"
#include "pluginterfaces/vst/ivstevents.h"
#include "pluginterfaces/vst/ivsthostapplication.h"
#include "pluginterfaces/vst/ivstmessage.h"
#include "pluginterfaces/vst/ivstmidicontrollers.h"
#include "pluginterfaces/vst/ivstparameterchanges.h"
#include "pluginterfaces/vst/ivstprocesscontext.h"
#include "zy_plugin_backend.h"

using namespace Steinberg;
using namespace Steinberg::Vst;

namespace Steinberg { namespace Vst {
DEF_CLASS_IID(IComponent)
DEF_CLASS_IID(IAudioProcessor)
DEF_CLASS_IID(IEditController)
DEF_CLASS_IID(IMidiMapping)
DEF_CLASS_IID(IComponentHandler)
DEF_CLASS_IID(IHostApplication)
DEF_CLASS_IID(IConnectionPoint)
DEF_CLASS_IID(IMessage)
DEF_CLASS_IID(IAttributeList)
DEF_CLASS_IID(IEventList)
DEF_CLASS_IID(IParameterChanges)
DEF_CLASS_IID(IParamValueQueue)
}}

namespace {

// ---------------------------------------------------------------- the host's own objects

// An object that belongs to the instance or to the program: the plugin's counting of its
// references does not end its life.
#define ZY_OWNED_BY_HOST                                                     \
    uint32 PLUGIN_API addRef() override { return 1; }                        \
    uint32 PLUGIN_API release() override { return 1; }

#define ZY_ONE_INTERFACE(Interface)                                          \
    tresult PLUGIN_API queryInterface(const TUID id, void** obj) override    \
    {                                                                        \
        if (FUnknownPrivate::iidEqual(id, FUnknown::iid) ||                  \
            FUnknownPrivate::iidEqual(id, Interface::iid))                   \
        {                                                                    \
            addRef();                                                        \
            *obj = static_cast<Interface*>(this);                            \
            return kResultOk;                                                \
        }                                                                    \
        *obj = nullptr;                                                      \
        return kNoInterface;                                                 \
    }

// An object the plugin asks the host to make, and releases itself.
#define ZY_COUNTED                                                           \
    uint32 refs = 1;                                                         \
    uint32 PLUGIN_API addRef() override { return ++refs; }                   \
    uint32 PLUGIN_API release() override                                     \
    {                                                                        \
        const uint32 left = --refs;                                          \
        if (left == 0) delete this;                                          \
        return left;                                                         \
    }

class Attributes final : public IAttributeList {
public:
    virtual ~Attributes() = default;
    ZY_COUNTED
    ZY_ONE_INTERFACE(IAttributeList)

    tresult PLUGIN_API setInt(AttrID id, int64 v) override { ints[id] = v; return kResultOk; }
    tresult PLUGIN_API getInt(AttrID id, int64& v) override { return Find(ints, id, v); }
    tresult PLUGIN_API setFloat(AttrID id, double v) override { floats[id] = v; return kResultOk; }
    tresult PLUGIN_API getFloat(AttrID id, double& v) override { return Find(floats, id, v); }
    tresult PLUGIN_API setString(AttrID id, const TChar* s) override
    {
        strings[id] = std::u16string(s);
        return kResultOk;
    }
    tresult PLUGIN_API getString(AttrID id, TChar* s, uint32 sizeInBytes) override
    {
        auto it = strings.find(id);
        const size_t room = sizeInBytes / sizeof(TChar);
        if (it == strings.end() || room == 0) return kResultFalse;
        const size_t n = std::min(it->second.size(), room - 1);
        std::copy_n(it->second.data(), n, s);
        s[n] = 0;
        return kResultOk;
    }
    tresult PLUGIN_API setBinary(AttrID id, const void* data, uint32 size) override
    {
        auto* bytes = static_cast<const char*>(data);
        binaries[id].assign(bytes, bytes + size);
        return kResultOk;
    }
    tresult PLUGIN_API getBinary(AttrID id, const void*& data, uint32& size) override
    {
        auto it = binaries.find(id);
        if (it == binaries.end()) return kResultFalse;
        data = it->second.data();
        size = (uint32)it->second.size();
        return kResultOk;
    }

private:
    template <class T>
    static tresult Find(const std::map<std::string, T>& in, AttrID id, T& v)
    {
        auto it = in.find(id);
        if (it == in.end()) return kResultFalse;
        v = it->second;
        return kResultOk;
    }
    std::map<std::string, int64>             ints;
    std::map<std::string, double>            floats;
    std::map<std::string, std::u16string>    strings;
    std::map<std::string, std::vector<char>> binaries;
};

class Message final : public IMessage {
public:
    virtual ~Message() { attributes->release(); }
    ZY_COUNTED
    ZY_ONE_INTERFACE(IMessage)

    FIDString PLUGIN_API getMessageID() override { return messageId.c_str(); }
    void PLUGIN_API setMessageID(FIDString id) override { messageId = id ? id : ""; }
    IAttributeList* PLUGIN_API getAttributes() override { return attributes; }

private:
    std::string messageId;
    Attributes* attributes = new Attributes();
};

class HostApplication final : public IHostApplication {
public:
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IHostApplication)

    tresult PLUGIN_API getName(String128 name) override
    {
        const char16_t text[] = u"Zylafaun";
        std::copy(std::begin(text), std::end(text), name);
        return kResultOk;
    }
    tresult PLUGIN_API createInstance(TUID cid, TUID id, void** obj) override
    {
        *obj = nullptr;
        if (FUnknownPrivate::iidEqual(cid, IMessage::iid) && FUnknownPrivate::iidEqual(id, IMessage::iid))
            *obj = static_cast<IMessage*>(new Message());
        else if (FUnknownPrivate::iidEqual(cid, IAttributeList::iid) && FUnknownPrivate::iidEqual(id, IAttributeList::iid))
            *obj = static_cast<IAttributeList*>(new Attributes());
        return *obj ? kResultOk : kResultFalse;
    }
};

HostApplication g_hostApplication;

// The plugin reports changes made in its own window here; there is no window yet.
class ComponentHandler final : public IComponentHandler {
public:
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IComponentHandler)

    tresult PLUGIN_API beginEdit(ParamID) override { return kResultOk; }
    tresult PLUGIN_API performEdit(ParamID, ParamValue) override { return kResultOk; }
    tresult PLUGIN_API endEdit(ParamID) override { return kResultOk; }
    tresult PLUGIN_API restartComponent(int32) override { return kResultOk; }
};

ComponentHandler g_componentHandler;

// A plugin's saved state, held in memory.
class MemoryStream final : public IBStream {
public:
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IBStream)

    tresult PLUGIN_API read(void* buffer, int32 numBytes, int32* numRead) override
    {
        const int64 n = std::max<int64>(0, std::min<int64>(numBytes, (int64)bytes.size() - position));
        std::memcpy(buffer, bytes.data() + position, (size_t)n);
        position += n;
        if (numRead) *numRead = (int32)n;
        return kResultOk;
    }
    tresult PLUGIN_API write(void* buffer, int32 numBytes, int32* numWritten) override
    {
        if (numBytes < 0) return kInvalidArgument;
        if (position + numBytes > (int64)bytes.size()) bytes.resize((size_t)(position + numBytes));
        std::memcpy(bytes.data() + position, buffer, (size_t)numBytes);
        position += numBytes;
        if (numWritten) *numWritten = numBytes;
        return kResultOk;
    }
    tresult PLUGIN_API seek(int64 pos, int32 mode, int64* result) override
    {
        const int64 from = mode == kIBSeekCur ? position : mode == kIBSeekEnd ? (int64)bytes.size() : 0;
        position = std::max<int64>(0, std::min<int64>(from + pos, (int64)bytes.size()));
        if (result) *result = position;
        return kResultOk;
    }
    tresult PLUGIN_API tell(int64* pos) override { *pos = position; return kResultOk; }

    std::vector<char> bytes;
    int64             position = 0;
};

class EventList final : public IEventList {
public:
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IEventList)

    int32 PLUGIN_API getEventCount() override { return (int32)events.size(); }
    tresult PLUGIN_API getEvent(int32 index, Event& e) override
    {
        if (index < 0 || index >= (int32)events.size()) return kInvalidArgument;
        e = events[index];
        return kResultOk;
    }
    tresult PLUGIN_API addEvent(Event& e) override { events.push_back(e); return kResultOk; }

    std::vector<Event> events;
};

class ParameterQueue final : public IParamValueQueue {
public:
    explicit ParameterQueue(ParamID p) : parameter(p) {}
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IParamValueQueue)

    ParamID PLUGIN_API getParameterId() override { return parameter; }
    int32 PLUGIN_API getPointCount() override { return (int32)points.size(); }
    tresult PLUGIN_API getPoint(int32 index, int32& sampleOffset, ParamValue& value) override
    {
        if (index < 0 || index >= (int32)points.size()) return kInvalidArgument;
        sampleOffset = points[index].first;
        value        = points[index].second;
        return kResultOk;
    }
    tresult PLUGIN_API addPoint(int32 sampleOffset, ParamValue value, int32& index) override
    {
        index = (int32)points.size();
        points.emplace_back(sampleOffset, value);
        return kResultOk;
    }

private:
    ParamID                                   parameter;
    std::vector<std::pair<int32, ParamValue>> points;
};

class ParameterChanges final : public IParameterChanges {
public:
    ZY_OWNED_BY_HOST
    ZY_ONE_INTERFACE(IParameterChanges)

    int32 PLUGIN_API getParameterCount() override { return (int32)queues.size(); }
    IParamValueQueue* PLUGIN_API getParameterData(int32 index) override
    {
        return index >= 0 && index < (int32)queues.size() ? queues[index].get() : nullptr;
    }
    IParamValueQueue* PLUGIN_API addParameterData(const ParamID& id, int32& index) override
    {
        for (index = 0; index < (int32)queues.size(); ++index)
            if (queues[index]->getParameterId() == id) return queues[index].get();
        queues.push_back(std::make_unique<ParameterQueue>(id));
        return queues.back().get();
    }
    void Add(ParamID id, int32 sampleOffset, ParamValue value)
    {
        int32 index = 0;
        addParameterData(id, index)->addPoint(sampleOffset, value, index);
    }

    std::vector<std::unique_ptr<ParameterQueue>> queues;
};

// ---------------------------------------------------------------- the instance

struct Instance {
    HMODULE            mod        = nullptr;
    bool               dllInited  = false;
    bool               comInited  = false;
    IPluginFactory*    factory    = nullptr;
    IComponent*        component  = nullptr;
    IAudioProcessor*   processor  = nullptr;
    IEditController*   controller = nullptr;
    IMidiMapping*      mapping    = nullptr;
    IConnectionPoint*  componentEnd  = nullptr;
    IConnectionPoint*  controllerEnd = nullptr;
    bool               componentInited  = false;
    bool               controllerInited = false; // only where it is an object of its own
    bool               active     = false;
    bool               processing = false;
    uint32_t           maxBlock   = 0;
    double             sampleRate = 0;
    int64              position   = 0;
    std::string        lastError;

    // Buffers for every audio bus; allocated in Initialize, pointer-stable afterwards.
    std::vector<std::vector<std::vector<float>>> inSamples, outSamples; // [bus][channel][frame]
    std::vector<std::vector<float*>>             inChannels, outChannels;
    std::vector<AudioBusBuffers>                 inBuses, outBuses;

    std::vector<ZyHostEvent> ordered;
};

int32_t Fail(Instance* inst, int32_t code, const char* text)
{
    if (inst) inst->lastError = text;
    Log("ERROR %d: %s", code, text);
    return code;
}

std::wstring Wide(const char* utf8)
{
    const int length = MultiByteToWideChar(CP_UTF8, 0, utf8, -1, nullptr, 0);
    std::wstring wide(length > 0 ? length - 1 : 0, L'\0');
    if (length > 1) MultiByteToWideChar(CP_UTF8, 0, utf8, -1, wide.data(), length);
    return wide;
}

// A VST3 plugin is one file, or a folder that holds the file for each kind of computer.
std::wstring LibraryPath(const char* utf8Path)
{
    std::wstring path = Wide(utf8Path);
    const DWORD attributes = GetFileAttributesW(path.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || !(attributes & FILE_ATTRIBUTE_DIRECTORY)) return path;
    const size_t slash = path.find_last_of(L"\\/");
    return path + L"\\Contents\\x86_64-win\\" + (slash == std::wstring::npos ? path : path.substr(slash + 1));
}

template <class T>
T* Query(FUnknown* from)
{
    void* obj = nullptr;
    return from && from->queryInterface(T::iid, &obj) == kResultOk ? static_cast<T*>(obj) : nullptr;
}

template <class T>
void Release(T*& p)
{
    if (p) p->release();
    p = nullptr;
}

// Work the plugin put off to its window thread, which is this one.
void RunPostedWork()
{
    MSG message;
    while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE))
    {
        TranslateMessage(&message);
        DispatchMessageW(&message);
    }
}

void Vst3_Destroy(void* handle)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst) return;
    if (inst->processing) inst->processor->setProcessing(false);
    if (inst->active) inst->component->setActive(false);
    if (inst->componentEnd && inst->controllerEnd)
    {
        inst->componentEnd->disconnect(inst->controllerEnd);
        inst->controllerEnd->disconnect(inst->componentEnd);
    }
    Release(inst->componentEnd);
    Release(inst->controllerEnd);
    Release(inst->mapping);
    if (inst->controller) inst->controller->setComponentHandler(nullptr);
    if (inst->controllerInited) inst->controller->terminate();
    Release(inst->controller);
    Release(inst->processor);
    if (inst->componentInited) inst->component->terminate();
    Release(inst->component);
    Release(inst->factory);
    RunPostedWork();
    if (inst->dllInited)
        if (auto exitDll = (bool (*)())GetProcAddress(inst->mod, "ExitDll")) exitDll();
    if (inst->mod) FreeLibrary(inst->mod);
    if (inst->comInited) CoUninitialize();
    delete inst;
}

// The first class of the library that calls itself an instrument, or else its first sound class.
bool FindInstrument(IPluginFactory* factory, TUID cid)
{
    auto* factory2 = Query<IPluginFactory2>(factory);
    bool found = false;
    const int32 count = factory->countClasses();
    for (int32 i = 0; i < count; ++i)
    {
        PClassInfo info{};
        if (factory->getClassInfo(i, &info) != kResultOk ||
            std::strcmp(info.category, kVstAudioEffectClass) != 0)
            continue;
        PClassInfo2 more{};
        const bool instrument = factory2 && factory2->getClassInfo2(i, &more) == kResultOk &&
                                std::strstr(more.subCategories, "Instrument") != nullptr;
        if (found && !instrument) continue;
        std::memcpy(cid, info.cid, sizeof(TUID));
        found = true;
        Log("found: %s (%s)", info.name, instrument ? more.subCategories : "not marked instrument");
        if (instrument) break;
    }
    Release(factory2);
    return found;
}

int32_t Vst3_LoadPlugin(const char* utf8Path, void** outHandle)
{
    auto* inst = new Instance();
    auto refuse = [&](int32_t code, const char* text)
    {
        Fail(inst, code, text);
        Vst3_Destroy(inst);
        return code;
    };

    // The plugin's window code needs COM on the thread that makes it. A caller that has it
    // in the other form already is served as well.
    inst->comInited = SUCCEEDED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED));

    inst->mod = LoadLibraryW(LibraryPath(utf8Path).c_str());
    if (!inst->mod)
    {
        char text[512];
        _snprintf_s(text, sizeof text, _TRUNCATE,
                    "plugin library would not load (Windows error %lu): %s", GetLastError(), utf8Path);
        return refuse(ZY_E_LOAD_FAILED, text);
    }
    if (auto initDll = (bool (*)())GetProcAddress(inst->mod, "InitDll"))
    {
        if (!initDll()) return refuse(ZY_E_LOAD_FAILED, "plugin entry init refused");
        inst->dllInited = true;
    }
    auto getFactory = (GetFactoryProc)GetProcAddress(inst->mod, "GetPluginFactory");
    inst->factory = getFactory ? getFactory() : nullptr;
    if (!inst->factory) return refuse(ZY_E_LOAD_FAILED, "library exports no plugin entry point");
    if (auto* factory3 = Query<IPluginFactory3>(inst->factory))
    {
        factory3->setHostContext(&g_hostApplication);
        factory3->release();
    }

    TUID cid;
    if (!FindInstrument(inst->factory, cid))
        return refuse(ZY_E_NO_INSTRUMENT, "plugin factory lists no instrument");
    if (inst->factory->createInstance(cid, IComponent::iid, (void**)&inst->component) != kResultOk || !inst->component)
        return refuse(ZY_E_PLUGIN_REJECTED, "the plugin's sound part could not be made");
    if (inst->component->initialize(&g_hostApplication) != kResultOk)
        return refuse(ZY_E_PLUGIN_REJECTED, "plugin init refused");
    inst->componentInited = true;
    inst->processor = Query<IAudioProcessor>(inst->component);
    if (!inst->processor) return refuse(ZY_E_NO_INSTRUMENT, "the plugin has no sound processing");

    // The part that holds the parameters: the same object, or one of its own.
    inst->controller = Query<IEditController>(inst->component);
    if (!inst->controller)
    {
        TUID controllerId;
        if (inst->component->getControllerClassId(controllerId) == kResultOk &&
            inst->factory->createInstance(controllerId, IEditController::iid, (void**)&inst->controller) == kResultOk &&
            inst->controller)
        {
            if (inst->controller->initialize(&g_hostApplication) != kResultOk)
                return refuse(ZY_E_PLUGIN_REJECTED, "the plugin's parameter part refused init");
            inst->controllerInited = true;
        }
    }
    if (inst->controller)
    {
        inst->controller->setComponentHandler(&g_componentHandler);
        inst->componentEnd  = Query<IConnectionPoint>(inst->component);
        inst->controllerEnd = Query<IConnectionPoint>(inst->controller);
        if (inst->controllerInited && inst->componentEnd && inst->controllerEnd)
        {
            inst->componentEnd->connect(inst->controllerEnd);
            inst->controllerEnd->connect(inst->componentEnd);
        }
        MemoryStream state;
        if (inst->component->getState(&state) == kResultOk)
        {
            state.position = 0;
            inst->controller->setComponentState(&state);
        }
        inst->mapping = Query<IMidiMapping>(inst->controller);
    }
    if (!inst->mapping) Log("the plugin takes no MIDI controllers");
    RunPostedWork();

    *outHandle = inst;
    return ZY_OK;
}

int32_t Vst3_Initialize(void* handle, double sampleRate, uint32_t maxBlockFrames)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !inst->processor || sampleRate <= 0 || maxBlockFrames == 0) return ZY_E_BAD_ARGUMENT;
    if (inst->active) return Fail(inst, ZY_E_BAD_ARGUMENT, "Initialize called twice");
    inst->maxBlock   = maxBlockFrames;
    inst->sampleRate = sampleRate;

    const int32 inCount  = inst->component->getBusCount(kAudio, kInput);
    const int32 outCount = inst->component->getBusCount(kAudio, kOutput);
    if (outCount < 1) return Fail(inst, ZY_E_NO_INSTRUMENT, "the plugin has no sound output");

    // Two channels are asked for on the main output; the plugin's own arrangement stands
    // where it refuses.
    std::vector<SpeakerArrangement> ins(inCount), outs(outCount);
    for (int32 i = 0; i < inCount; ++i) inst->processor->getBusArrangement(kInput, i, ins[i]);
    for (int32 i = 0; i < outCount; ++i) inst->processor->getBusArrangement(kOutput, i, outs[i]);
    outs[0] = SpeakerArr::kStereo;
    inst->processor->setBusArrangements(ins.data(), inCount, outs.data(), outCount);

    auto allocate = [&](BusDirection direction, int32 count,
                        std::vector<std::vector<std::vector<float>>>& samples,
                        std::vector<std::vector<float*>>& channels, std::vector<AudioBusBuffers>& buses)
    {
        samples.resize(count);
        channels.resize(count);
        buses.resize(count);
        for (int32 b = 0; b < count; ++b)
        {
            BusInfo info{};
            const int32 n = inst->component->getBusInfo(kAudio, direction, b, info) == kResultOk ? info.channelCount : 2;
            samples[b].assign(n, std::vector<float>(maxBlockFrames, 0.0f));
            for (auto& channel : samples[b]) channels[b].push_back(channel.data());
            buses[b].numChannels      = n;
            buses[b].channelBuffers32 = channels[b].data();
        }
    };
    allocate(kInput, inCount, inst->inSamples, inst->inChannels, inst->inBuses);
    allocate(kOutput, outCount, inst->outSamples, inst->outChannels, inst->outBuses);
    if (inst->outBuses[0].numChannels < 1)
        return Fail(inst, ZY_E_NO_INSTRUMENT, "the plugin's main output has no channels");
    Log("audio buses: %d in, %d out (main out: %d channels), rate %.0f, block %u",
        inCount, outCount, inst->outBuses[0].numChannels, sampleRate, maxBlockFrames);

    ProcessSetup setup{ kOffline, kSample32, (int32)maxBlockFrames, sampleRate };
    if (inst->processor->setupProcessing(setup) != kResultOk)
        return Fail(inst, ZY_E_PLUGIN_REJECTED, "plugin refused the processing setup");

    inst->component->activateBus(kAudio, kOutput, 0, true);
    for (int32 i = 0; i < inst->component->getBusCount(kEvent, kInput); ++i)
        inst->component->activateBus(kEvent, kInput, i, true);
    if (inst->component->setActive(true) != kResultOk)
        return Fail(inst, ZY_E_PLUGIN_REJECTED, "plugin refused activate");
    inst->active = true;
    inst->processor->setProcessing(true); // many plugins answer "not implemented", which is no refusal
    inst->processing = true;
    Log("latency reported: %u samples", inst->processor->getLatencySamples());
    RunPostedWork();
    return ZY_OK;
}

// A preset file of the VST3 form (.vstpreset): a head, the class it is for, the place of a
// list at its end, and the parts the list names. The part "Comp" is the plugin's state.
int32_t Vst3_LoadPresetFile(void* handle, const char* utf8PresetPath)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !inst->component || !utf8PresetPath) return ZY_E_BAD_ARGUMENT;

    MemoryStream file;
    FILE* f = nullptr;
    if (_wfopen_s(&f, Wide(utf8PresetPath).c_str(), L"rb") != 0 || !f)
        return Fail(inst, ZY_E_PRESET_REJECTED, "the preset file could not be opened");
    char chunk[65536];
    for (size_t n; (n = std::fread(chunk, 1, sizeof chunk, f)) > 0;)
        file.bytes.insert(file.bytes.end(), chunk, chunk + n);
    std::fclose(f);

    const size_t size = file.bytes.size();
    auto number = [&](size_t at, auto& value) { std::memcpy(&value, file.bytes.data() + at, sizeof value); };
    int64 listAt = 0;
    int32 parts  = 0;
    if (size < 48 || std::memcmp(file.bytes.data(), "VST3", 4) != 0)
        return Fail(inst, ZY_E_PRESET_REJECTED, "this is no VST3 preset file");
    number(40, listAt);
    if (listAt < 48 || (size_t)listAt + 8 > size || std::memcmp(file.bytes.data() + listAt, "List", 4) != 0)
        return Fail(inst, ZY_E_PRESET_REJECTED, "the preset file is damaged");
    number((size_t)listAt + 4, parts);
    for (int32 i = 0; i < parts && (size_t)listAt + 8 + (size_t)(i + 1) * 20 <= size; ++i)
    {
        const size_t entry = (size_t)listAt + 8 + (size_t)i * 20;
        if (std::memcmp(file.bytes.data() + entry, "Comp", 4) != 0) continue;
        int64 at = 0, length = 0;
        number(entry + 4, at);
        number(entry + 12, length);
        if (at < 0 || length < 0 || (uint64_t)at > size || (uint64_t)length > size - (size_t)at) break;
        MemoryStream state;
        state.bytes.assign(file.bytes.begin() + (size_t)at, file.bytes.begin() + (size_t)(at + length));
        if (inst->component->setState(&state) != kResultOk) break;
        state.position = 0;
        if (inst->controller) inst->controller->setComponentState(&state);
        RunPostedWork();
        Log("preset loaded: %s", utf8PresetPath);
        return ZY_OK;
    }
    return Fail(inst, ZY_E_PRESET_REJECTED, "the plugin refused the preset file");
}

int32_t Vst3_ProcessBlock(void* handle, const ZyHostEvent* eventArray, int32_t eventCount,
                          float* outLeft, float* outRight, uint32_t frameCount)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst || !outLeft || !outRight || frameCount == 0 || (eventCount > 0 && !eventArray) || eventCount < 0)
        return ZY_E_BAD_ARGUMENT;
    if (!inst->processing) return Fail(inst, ZY_E_NOT_INITIALIZED, "ProcessBlock before Initialize");
    if (frameCount > inst->maxBlock) return Fail(inst, ZY_E_BAD_ARGUMENT, "frameCount exceeds maxBlockFrames");

    inst->ordered.assign(eventArray, eventArray + eventCount);
    for (auto& e : inst->ordered) e.sampleOffset = std::clamp(e.sampleOffset, 0, (int32_t)frameCount - 1);
    std::stable_sort(inst->ordered.begin(), inst->ordered.end(),
                     [](const ZyHostEvent& a, const ZyHostEvent& b) { return a.sampleOffset < b.sampleOffset; });

    EventList        events;
    ParameterChanges changes;
    auto control = [&](const ZyHostEvent& e, CtrlNumber number)
    {
        ParamID id = 0;
        if (inst->mapping && inst->mapping->getMidiControllerAssignment(0, e.channel, number, id) == kResultOk)
            changes.Add(id, e.sampleOffset, std::clamp((double)e.value, 0.0, 1.0));
    };
    for (const auto& e : inst->ordered)
    {
        Event v{};
        v.sampleOffset = e.sampleOffset;
        switch (e.type)
        {
        case ZY_EVENT_NOTE_ON:
            v.type   = Event::kNoteOnEvent;
            v.noteOn = { e.channel, e.pitch, 0.0f, e.value, 0, e.noteId };
            events.addEvent(v);
            break;
        case ZY_EVENT_NOTE_OFF:
            v.type    = Event::kNoteOffEvent;
            v.noteOff = { e.channel, e.pitch, 0.0f, e.noteId, 0.0f };
            events.addEvent(v);
            break;
        case ZY_EVENT_PRESSURE:
            v.type         = Event::kPolyPressureEvent;
            v.polyPressure = { e.channel, e.pitch, e.value, e.noteId };
            events.addEvent(v);
            break;
        case ZY_EVENT_CHANNEL_PRESSURE:
            control(e, kAfterTouch);
            break;
        case ZY_EVENT_CONTROLLER:
            control(e, (CtrlNumber)e.pitch);
            break;
        case ZY_EVENT_PROGRAM_CHANGE:
            v.type      = Event::kLegacyMIDICCOutEvent;
            v.midiCCOut = { (uint8)kCtrlProgramChange, (int8)e.channel, (int8)e.pitch, 0 };
            events.addEvent(v);
            break;
        default:
            return Fail(inst, ZY_E_BAD_ARGUMENT, "unknown event type code");
        }
    }

    for (auto& bus : inst->outSamples)
        for (auto& channel : bus) std::fill_n(channel.begin(), frameCount, 0.0f);

    ProcessContext context{};
    context.state              = ProcessContext::kPlaying | ProcessContext::kTempoValid |
                                 ProcessContext::kProjectTimeMusicValid | ProcessContext::kContTimeValid;
    context.sampleRate         = inst->sampleRate;
    context.projectTimeSamples = context.continousTimeSamples = inst->position;
    context.tempo              = 120.0;
    context.projectTimeMusic   = (double)inst->position / inst->sampleRate * 2.0;

    EventList        noEvents;
    ParameterChanges noChanges;
    ProcessData data;
    data.processMode            = kOffline;
    data.symbolicSampleSize     = kSample32;
    data.numSamples             = (int32)frameCount;
    data.numInputs              = (int32)inst->inBuses.size();
    data.numOutputs             = (int32)inst->outBuses.size();
    data.inputs                 = inst->inBuses.empty() ? nullptr : inst->inBuses.data();
    data.outputs                = inst->outBuses.data();
    data.inputParameterChanges  = &changes;
    data.outputParameterChanges = &noChanges;
    data.inputEvents            = &events;
    data.outputEvents           = &noEvents;
    data.processContext         = &context;
    const tresult result = inst->processor->process(data);
    RunPostedWork();
    if (result != kResultOk) return Fail(inst, ZY_E_PROCESS_FAILED, "plugin reported a processing error");
    inst->position += frameCount;

    const float* left  = inst->outSamples[0][0].data();
    const float* right = inst->outSamples[0].size() > 1 ? inst->outSamples[0][1].data() : left;
    std::memcpy(outLeft, left, frameCount * sizeof(float));
    std::memcpy(outRight, right, frameCount * sizeof(float));
    return ZY_OK;
}

int32_t Vst3_GetLastError(void* handle, char* utf8Buffer, int32_t bufferLen)
{
    auto* inst = static_cast<Instance*>(handle);
    if (!inst) return 0;
    const int32_t length = (int32_t)inst->lastError.size();
    if (utf8Buffer && bufferLen > 0)
    {
        const int32_t n = std::min(length, bufferLen - 1);
        std::memcpy(utf8Buffer, inst->lastError.data(), n);
        utf8Buffer[n] = '\0';
    }
    return length;
}

} // namespace

const PluginBackend g_vst3Backend = {
    Vst3_LoadPlugin, Vst3_Initialize, Vst3_LoadPresetFile,
    Vst3_ProcessBlock, Vst3_Destroy, Vst3_GetLastError,
};

#ifdef ZY_VST3_PROBE
// For the probe program only: the parts of a loaded plugin, to list what it offers.
void Vst3_ProbeParts(void* handle, IComponent** component, IEditController** controller)
{
    auto* inst  = static_cast<Instance*>(handle);
    *component  = inst->component;
    *controller = inst->controller;
}
#endif
