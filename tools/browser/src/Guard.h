#pragma once
#include <windows.h>
#include <eh.h>
#include <atomic>

// A fault in here, or in the browser's own code that Windows loads into the game, would close the
// whole game: C# can't catch those. So everything that comes in from outside (the game's calls,
// the browser's callbacks, captured frames) runs inside Guard(), which ends that one piece of work
// instead and remembers the code of the fault.
//
// It is no licence for carelessness: Windows closes the program at once, without asking anyone,
// when it finds the heap damaged. Needs /EHa.

struct HardwareFault { unsigned long code; };

extern std::atomic<unsigned long> g_lastFault;

class FaultsAsExceptions {
    _se_translator_function before_;
public:
    FaultsAsExceptions() : before_(_set_se_translator([](unsigned int code, EXCEPTION_POINTERS*) { throw HardwareFault{ code }; })) {}
    ~FaultsAsExceptions() { _set_se_translator(before_); }
    FaultsAsExceptions(const FaultsAsExceptions&) = delete;
    FaultsAsExceptions& operator=(const FaultsAsExceptions&) = delete;
};

// True when the work ran to its end.
template <class Work> bool Guard(Work&& work) noexcept {
    FaultsAsExceptions on;
    try { work(); return true; }
    catch (const HardwareFault& fault) { g_lastFault = fault.code; }
    catch (...) { }
    return false;
}
