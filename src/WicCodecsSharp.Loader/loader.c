// The loader of the x64 codec.
//
// Native AOT fixes the instruction set of a DLL when it is compiled, so the x64 codec comes in two builds: one for every
// x64 processor (WicCodecsSharp_x64.dll) and one for processors of the level x86-64-v3, which has AVX2
// (WicCodecsSharp_x64_avx2.dll). The runtime of the second ends the process on a processor without these instructions.
// This DLL is the one that is registered. It looks at the processor before any code of the codec runs, loads the build
// that fits from its own folder and passes the COM exports on.
//
// It is linked without the C runtime: kernel32 is its only import.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <intrin.h>

#define BASELINE_NAME L"WicCodecsSharp_x64.dll"
#define AVX2_NAME L"WicCodecsSharp_x64_avx2.dll"

// Any value but 0 makes the loader take the build for every processor: to compare the two, or to rule the other out
#define BASELINE_VARIABLE L"WICCODECSSHARP_NO_AVX2"

// The longest path Windows knows, in characters
#define PATH_CAPACITY 32768

typedef HRESULT (__stdcall *GetClassObjectFunction)(const GUID *clsid, const GUID *iid, void **result);
typedef HRESULT (__stdcall *UnregisterFunction)(void);
typedef HRESULT (__stdcall *RegisterAsFunction)(const WCHAR *modulePath);

extern IMAGE_DOS_HEADER __ImageBase;

static INIT_ONCE s_once = INIT_ONCE_STATIC_INIT;
static WCHAR s_path[PATH_CAPACITY];
static HMODULE s_codec;
static GetClassObjectFunction s_getClassObject;
static volatile LONG s_error;

// Whether the processor and the operating system have everything the level x86-64-v3 consists of. The build for AVX2
// may use any of it, and its runtime checks for it when it starts: what is asked here must not be less.
static BOOL SupportsAvx2Build(void)
{
    // CPUID 1, ECX: SSE3 (0), SSSE3 (9), FMA (12), CMPXCHG16B (13), SSE4.1 (19), SSE4.2 (20), MOVBE (22), POPCNT (23),
    // OSXSAVE (27), AVX (28), F16C (29)
    const int basic = (1 << 0) | (1 << 9) | (1 << 12) | (1 << 13) | (1 << 19) | (1 << 20) | (1 << 22) | (1 << 23) | (1 << 27) | (1 << 28) | (1 << 29);

    // CPUID 7, EBX: BMI1 (3), AVX2 (5), BMI2 (8)
    const int extended = (1 << 3) | (1 << 5) | (1 << 8);

    // CPUID 80000001h, ECX: LAHF and SAHF (0), LZCNT (5)
    const int amd = (1 << 0) | (1 << 5);

    int registers[4];

    __cpuid(registers, 0);
    if (registers[0] < 7)
    {
        return FALSE;
    }

    __cpuid(registers, 1);
    if ((registers[2] & basic) != basic)
    {
        return FALSE;
    }

    // The operating system saves the XMM (1) and YMM (2) registers when it switches threads
    if ((_xgetbv(0) & 6) != 6)
    {
        return FALSE;
    }

    __cpuidex(registers, 7, 0);
    if ((registers[1] & extended) != extended)
    {
        return FALSE;
    }

    __cpuid(registers, 0x80000000);
    if ((unsigned int)registers[0] < 0x80000001)
    {
        return FALSE;
    }

    __cpuid(registers, 0x80000001);
    return (registers[2] & amd) == amd;
}

static BOOL IsBaselineForced(void)
{
    WCHAR value[4];
    DWORD length = GetEnvironmentVariableW(BASELINE_VARIABLE, value, ARRAYSIZE(value));
    return length != 0 && !(length == 1 && value[0] == L'0');
}

// Loads a DLL that lies next to this one. s_path holds the folder, directoryLength characters with the last backslash.
static HMODULE LoadSibling(DWORD directoryLength, const WCHAR *name)
{
    if (directoryLength + (DWORD)lstrlenW(name) + 1 > PATH_CAPACITY)
    {
        SetLastError(ERROR_FILENAME_EXCED_RANGE);
        return NULL;
    }

    lstrcpyW(s_path + directoryLength, name);
    return LoadLibraryExW(s_path, NULL, LOAD_WITH_ALTERED_SEARCH_PATH);
}

static DWORD LastErrorOr(DWORD fallback)
{
    DWORD error = GetLastError();
    return error != ERROR_SUCCESS ? error : fallback;
}

static BOOL CALLBACK LoadCodec(PINIT_ONCE once, PVOID parameter, PVOID *context)
{
    HMODULE codec = NULL;
    GetClassObjectFunction getClassObject;
    DWORD length;

    UNREFERENCED_PARAMETER(once);
    UNREFERENCED_PARAMETER(parameter);
    UNREFERENCED_PARAMETER(context);

    length = GetModuleFileNameW((HMODULE)&__ImageBase, s_path, PATH_CAPACITY);
    if (length == 0 || length >= PATH_CAPACITY)
    {
        InterlockedExchange(&s_error, (LONG)(length == 0 ? LastErrorOr(ERROR_MOD_NOT_FOUND) : ERROR_FILENAME_EXCED_RANGE));
        return FALSE;
    }

    while (length > 0 && s_path[length - 1] != L'\\' && s_path[length - 1] != L'/')
    {
        length--;
    }

    if (SupportsAvx2Build() && !IsBaselineForced())
    {
        codec = LoadSibling(length, AVX2_NAME);
    }

    // Also when the build for AVX2 is not there: a folder with the other build alone works on every processor
    if (codec == NULL)
    {
        codec = LoadSibling(length, BASELINE_NAME);
    }

    if (codec == NULL)
    {
        InterlockedExchange(&s_error, (LONG)LastErrorOr(ERROR_MOD_NOT_FOUND));
        return FALSE;
    }

    getClassObject = (GetClassObjectFunction)GetProcAddress(codec, "DllGetClassObject");
    if (getClassObject == NULL)
    {
        InterlockedExchange(&s_error, ERROR_PROC_NOT_FOUND);
        FreeLibrary(codec);
        return FALSE;
    }

    s_getClassObject = getClassObject;
    s_codec = codec;
    return TRUE;
}

// Loads the codec at the first call, not when this DLL is loaded: a DLL must not load another from its entry point.
// A failure is not remembered, the next call tries again.
static HRESULT EnsureCodec(void)
{
    if (InitOnceExecuteOnce(&s_once, LoadCodec, NULL, NULL))
    {
        return S_OK;
    }

    return HRESULT_FROM_WIN32((DWORD)s_error != ERROR_SUCCESS ? (DWORD)s_error : ERROR_MOD_NOT_FOUND);
}

HRESULT __stdcall DllGetClassObject(const GUID *clsid, const GUID *iid, void **result)
{
    HRESULT hr;

    if (result == NULL)
    {
        return E_POINTER;
    }

    *result = NULL;
    hr = EnsureCodec();
    return FAILED(hr) ? hr : s_getClassObject(clsid, iid, result);
}

// Never: the codec cannot be unloaded, and nothing is gained by unloading this DLL without it
HRESULT __stdcall DllCanUnloadNow(void)
{
    return S_FALSE;
}

// regsvr32: the codec writes the registration, with the path of this DLL in place of its own
HRESULT __stdcall DllRegisterServer(void)
{
    RegisterAsFunction registerAs;
    WCHAR *path;
    DWORD length;
    HRESULT hr = EnsureCodec();

    if (FAILED(hr))
    {
        return hr;
    }

    registerAs = (RegisterAsFunction)GetProcAddress(s_codec, "DllRegisterServerAs");
    if (registerAs == NULL)
    {
        return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
    }

    path = (WCHAR *)HeapAlloc(GetProcessHeap(), 0, PATH_CAPACITY * sizeof(WCHAR));
    if (path == NULL)
    {
        return E_OUTOFMEMORY;
    }

    length = GetModuleFileNameW((HMODULE)&__ImageBase, path, PATH_CAPACITY);
    hr = length == 0 || length >= PATH_CAPACITY ? HRESULT_FROM_WIN32(ERROR_FILENAME_EXCED_RANGE) : registerAs(path);
    HeapFree(GetProcessHeap(), 0, path);
    return hr;
}

HRESULT __stdcall DllUnregisterServer(void)
{
    UnregisterFunction unregister;
    HRESULT hr = EnsureCodec();

    if (FAILED(hr))
    {
        return hr;
    }

    unregister = (UnregisterFunction)GetProcAddress(s_codec, "DllUnregisterServer");
    return unregister != NULL ? unregister() : HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
}
