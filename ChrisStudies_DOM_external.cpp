#include "sierrachart.h"

#include <windows.h>

#include <cstdio>
#include <cstdint>
#include <cstring>
#include <algorithm>
#include <atomic>
#include <cmath>
#include <vector>

SCDLLName("Chris Studies - DOM External")

namespace ChrisDOMExternal
{
    static constexpr const char* BUILD = "BUILD_001_EXTERNAL_LIVE_MERGE";
    // Wire-protocol tag written as the first field of the merge_preview.txt
    // "H|" header. The external DOM may validate this token, so it is kept at
    // the value the DOM was built against and is intentionally decoupled from
    // the human-facing BUILD label above. Do NOT bump this to match BUILD
    // unless the DOM reader is updated to accept the new token.
    static constexpr const char* MERGE_PROTOCOL_TAG =
        "BUILD_023_ACTIVE_BAR_PREVIEW";
    static constexpr const char* CONTROL_MAPPING_NAME =
        "Local\\ChrisStudies_TestDOMChartControl_v1";
    static constexpr const char* TRAINING_LOG_DIR =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart";
    static constexpr const char* TRAINING_SESSION_LOG_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\ChrisStudies_TestDOM_Chart_SESSION.jsonl";
    static constexpr const char* TRAINING_CURRENT_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\ChrisStudies_TestDOM_Chart_CURRENT_RIGHT_EDGE.json";
    static constexpr const char* MERGE_PREVIEW_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview.txt";
    static constexpr const char* MERGE_PREVIEW_TEMP_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview.tmp";
    static constexpr const char* MERGE_PREVIEW_ES_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview_ES.txt";
    static constexpr const char* MERGE_PREVIEW_ES_TEMP_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview_ES.tmp";
    static constexpr const char* SHOW_DEBUG_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\show_debug.log";
    static constexpr const char* SHOW_STATE_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\show_state_current.txt";
    static constexpr uint32_t CONTROL_LAYOUT_VERSION = 1;
    static constexpr int CONTROL_MAPPING_SIZE = 128;
    static constexpr int PKEY_STATE = 1;
    static constexpr int LINE_STATUS_LABEL = 9101001;
    static constexpr int SG_SOURCE_BARS = 11;
    static constexpr int SG_FIRST_SOURCE_INDEX = 12;
    static constexpr int SG_LAST_SOURCE_INDEX = 13;
    static constexpr int SG_PAUSE_BARS = 14;
    static constexpr int SG_MERGE_MARK = 15;
    static constexpr int LINE_MERGE_START = 9101002;
    static constexpr int LINE_MERGE_REASON = 9101003;
    static constexpr int LINE_AUTO_REVIEW_FOCUS = 9101004;
    static constexpr int LINE_SHOW_LOOKBACK_START = 9101005;
    static constexpr int LINE_SHOW_LOOKBACK_END = 9101006;
    static constexpr int LINE_LEARN_LABEL_BASE = 9102000;
    static constexpr int MAX_LEARN_LABELS = 300;
    static constexpr int LIVE_RAW_HISTORY_BARS = 720;
    static constexpr bool ENABLE_STATE_FILE = false;

    struct ControlMapping
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t BarSeconds;
        uint32_t SourceChartNumber;
        uint32_t ReservedCommand;
        uint64_t UpdateCounter;
        int64_t AppUnixMs;
        uint8_t Reserved[88];
    };

    static_assert(sizeof(ControlMapping) == CONTROL_MAPPING_SIZE,
        "TestDOM chart control mapping must stay 128 bytes.");

    static bool IsEsLikeSymbol(const char* symbol)
    {
        if (symbol == nullptr)
            return false;

        char text[8] = {};
        int count = 0;
        for (const char* p = symbol; *p != '\0' && count < 7; ++p)
        {
            char c = *p;
            if (c >= 'a' && c <= 'z')
                c = static_cast<char>(c - 'a' + 'A');
            if (c < 'A' || c > 'Z')
                break;
            text[count++] = c;
        }

        return (count >= 2 && text[0] == 'E' && text[1] == 'S')
            || (count >= 3 && text[0] == 'M' && text[1] == 'E'
                && text[2] == 'S');
    }

    struct RuntimeState
    {
        HANDLE ControlHandle = nullptr;
        ControlMapping* Control = nullptr;
        int LastEffectiveSeconds = 0;
        int LastOutputBars = 0;
        int LastLoggedVisibleFirstRaw = -1;
        int LastLoggedVisibleLastRaw = -1;
        int LastLoggedRightIndex = -1;
        int LastLoggedOutputBars = -1;
        int LastLoggedSeconds = 0;
        int64_t LastLoggedRightBarMs = INT64_MIN;
        float LastLoggedOpen = 0.0f;
        float LastLoggedHigh = 0.0f;
        float LastLoggedLow = 0.0f;
        float LastLoggedClose = 0.0f;
        bool TrainingSessionStarted = false;
        bool ManualMergeSessionActive = false;
        int ManualMergeAnchorSourceIndex = -1;
        int ManualMergeFocusSourceIndex = -1;
        int LastMergeFocusIndex = -1;
        int LastMergeLineIndex = -1;
        int LastEvaluatedMergeSourceIndex = -1;
        int LastEvaluatedMergeIndex = -1;
        int LastEvaluatedMergeDecision = 0;
        SCString LastEvaluatedMergeReason;
        bool AutoReviewActive = false;
        int AutoReviewIndex = -1;
        int64_t AutoReviewLastStepMs = 0;
        int LastAutoReviewLoggedIndex = -1;
        int LastLearnAnchorIndex = -1;
        int LastMode = -1;
        int LastRequestedHHMM = -1;
        int LastRequestedThroughHHMM = -1;
        int LastRequestedShowBarsFromStart = -1;
        int LastRequestedShowKeepRecentRawBars = -1;
        int LastRequestedShowDriverMode = -1;
        int LastRequestedShowThroughOffsetBars = -1;
        int LastShowPreviewThroughIndex = -1;
        int ShowStepBaseActiveOutputIndex = -1;
        int ShowLookbackAnchorOutputIndex = -1;
        int ShowLookbackBaseVisibleOutputIndex = -1;
        int ShowLookbackBaseActiveOutputIndex = -1;
        int ShowLookbackNeedsBaseCapture = 0;
        int ShowControlledThroughOutputIndex = -1;
    };

    struct ContextBar
    {
        int64_t BucketStartMs = 0;
        SCDateTime DateTime;
        float Open = 0.0f;
        float High = 0.0f;
        float Low = 0.0f;
        float Close = 0.0f;
        float Volume = 0.0f;
        float NumTrades = 0.0f;
        float BidVolume = 0.0f;
        float AskVolume = 0.0f;
        float PocPrice = 0.0f;
        float PocVolume = 0.0f;
        int SourceBars = 0;
        int FirstSourceIndex = -1;
        int LastSourceIndex = -1;
        int PauseBars = 0;
        int MergeMark = 0;
    };

    static int ClampInt(const int value, const int low, const int high)
    {
        if (value < low)
            return low;
        if (value > high)
            return high;
        return value;
    }

    static float MaxFloat(const float a, const float b)
    {
        return a > b ? a : b;
    }

    static float MinFloat(const float a, const float b)
    {
        return a < b ? a : b;
    }

    static int MaxInt(const int a, const int b)
    {
        return a > b ? a : b;
    }

    static int MinInt(const int a, const int b)
    {
        return a < b ? a : b;
    }

    static int AbsInt(const int value)
    {
        return value < 0 ? -value : value;
    }

    static int64_t NowUnixMs()
    {
        FILETIME fileTime = {};
        GetSystemTimeAsFileTime(&fileTime);

        ULARGE_INTEGER value = {};
        value.LowPart = fileTime.dwLowDateTime;
        value.HighPart = fileTime.dwHighDateTime;

        static constexpr uint64_t WINDOWS_TO_UNIX_100NS =
            116444736000000000ULL;
        if (value.QuadPart <= WINDOWS_TO_UNIX_100NS)
            return 0;

        return static_cast<int64_t>(
            (value.QuadPart - WINDOWS_TO_UNIX_100NS) / 10000ULL);
    }

    static void AppendShowDebug(const char* line)
    {
        (void)line;
    }

    static RuntimeState* GetState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_STATE);
        if (pointer == nullptr)
            pointer = new RuntimeState();

        return static_cast<RuntimeState*>(pointer);
    }

    static void CloseState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_STATE);
        RuntimeState* state = static_cast<RuntimeState*>(pointer);
        if (state == nullptr)
            return;

        if (state->Control != nullptr)
        {
            UnmapViewOfFile(state->Control);
            state->Control = nullptr;
        }
        if (state->ControlHandle != nullptr)
        {
            CloseHandle(state->ControlHandle);
            state->ControlHandle = nullptr;
        }

        delete state;
        pointer = nullptr;
    }

    static bool EnsureControlMapping(SCStudyInterfaceRef sc,
        RuntimeState& state, const int defaultSeconds)
    {
        if (state.Control != nullptr)
            return true;

        state.ControlHandle = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, CONTROL_MAPPING_SIZE, CONTROL_MAPPING_NAME);
        if (state.ControlHandle == nullptr)
        {
            (void)sc;
            return false;
        }

        void* view = MapViewOfFile(state.ControlHandle, FILE_MAP_ALL_ACCESS,
            0, 0, CONTROL_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(state.ControlHandle);
            state.ControlHandle = nullptr;
            return false;
        }

        state.Control = static_cast<ControlMapping*>(view);
        if (state.Control->LayoutVersion != CONTROL_LAYOUT_VERSION)
        {
            state.Control->Sequence = 1;
            state.Control->LayoutVersion = CONTROL_LAYOUT_VERSION;
            state.Control->Enabled = 1;
            state.Control->BarSeconds =
                static_cast<uint32_t>(ClampInt(defaultSeconds, 1, 300));
            state.Control->SourceChartNumber =
                static_cast<uint32_t>(sc.ChartNumber);
            state.Control->ReservedCommand = 0;
            state.Control->UpdateCounter = 0;
            state.Control->AppUnixMs = 0;
            std::fill(std::begin(state.Control->Reserved),
                std::end(state.Control->Reserved), 0);
            state.Control->Sequence = 2;
        }

        return true;
    }

    static int ReadRemoteBarSeconds(const RuntimeState& state,
        const int fallbackSeconds)
    {
        if (state.Control == nullptr)
            return fallbackSeconds;

        for (int attempt = 0; attempt < 3; ++attempt)
        {
            const uint32_t seq1 = state.Control->Sequence;
            if ((seq1 & 1u) != 0u)
                continue;

            const ControlMapping snapshot = *state.Control;
            const uint32_t seq2 = state.Control->Sequence;
            if (seq1 != seq2 || (seq2 & 1u) != 0u)
                continue;

            if (snapshot.LayoutVersion != CONTROL_LAYOUT_VERSION ||
                snapshot.Enabled == 0)
                return fallbackSeconds;

            const int seconds = static_cast<int>(snapshot.BarSeconds);
            if (seconds >= 1 && seconds <= 300)
                return seconds;
        }

        return fallbackSeconds;
    }

    static float PriceOrClose(const float value, const float close)
    {
        return value != 0.0f ? value : close;
    }

    static bool SourceBarIsUsable(SCStudyInterfaceRef sc, const int index)
    {
        if (index < 0 || index >= sc.ArraySize)
            return false;

        const float close = sc.BaseDataIn[SC_LAST][index];
        const float high = sc.BaseDataIn[SC_HIGH][index];
        const float low = sc.BaseDataIn[SC_LOW][index];
        return close != 0.0f || high != 0.0f || low != 0.0f;
    }

    static void AddSourceBarToContextBar(SCStudyInterfaceRef sc,
        const int sourceIndex, ContextBar& bar)
    {
        const float close = sc.BaseDataIn[SC_LAST][sourceIndex];
        const float open = PriceOrClose(sc.BaseDataIn[SC_OPEN][sourceIndex],
            close);
        const float high = PriceOrClose(sc.BaseDataIn[SC_HIGH][sourceIndex],
            MaxFloat(open, close));
        const float low = PriceOrClose(sc.BaseDataIn[SC_LOW][sourceIndex],
            MinFloat(open, close));

        if (bar.SourceBars == 0)
        {
            bar.DateTime = sc.BaseDateTimeIn[sourceIndex];
            bar.Open = open;
            bar.High = high;
            bar.Low = low;
            bar.Close = close;
            bar.FirstSourceIndex = sourceIndex;
        }
        else
        {
            bar.High = MaxFloat(bar.High, high);
            bar.Low = MinFloat(bar.Low, low);
            bar.Close = close;
        }

        bar.Volume += sc.BaseDataIn[SC_VOLUME][sourceIndex];
        bar.NumTrades += sc.BaseDataIn[SC_NUM_TRADES][sourceIndex];
        bar.BidVolume += sc.BaseDataIn[SC_BIDVOL][sourceIndex];
        bar.AskVolume += sc.BaseDataIn[SC_ASKVOL][sourceIndex];
        bar.LastSourceIndex = sourceIndex;
        ++bar.SourceBars;
    }

    static void MergeContextBars(ContextBar& target, const ContextBar& source)
    {
        if (target.SourceBars <= 0)
        {
            target = source;
            return;
        }

        const bool sourceIsPause =
            source.High <= target.High && source.Low >= target.Low;
        const int sourcePauseBars = source.PauseBars > 0
            ? source.PauseBars
            : (sourceIsPause ? MaxInt(1, source.SourceBars) : 0);

        target.High = MaxFloat(target.High, source.High);
        target.Low = MinFloat(target.Low, source.Low);
        target.Close = source.Close;
        target.Volume += source.Volume;
        target.NumTrades += source.NumTrades;
        target.BidVolume += source.BidVolume;
        target.AskVolume += source.AskVolume;
        target.SourceBars += source.SourceBars;
        target.PauseBars += sourcePauseBars;
        if (target.FirstSourceIndex < 0 ||
            (source.FirstSourceIndex >= 0 &&
                source.FirstSourceIndex < target.FirstSourceIndex))
        {
            target.FirstSourceIndex = source.FirstSourceIndex;
        }
        if (source.LastSourceIndex > target.LastSourceIndex)
            target.LastSourceIndex = source.LastSourceIndex;
        target.PocPrice = 0.0f;
        target.PocVolume = 0.0f;
    }

    struct PocLevel
    {
        int PriceInTicks = 0;
        double Volume = 0.0;
    };

    static void AssignVolumePocFromSourceRange(SCStudyInterfaceRef sc,
        ContextBar& bar)
    {
        bar.PocPrice = 0.0f;
        bar.PocVolume = 0.0f;
        if (bar.FirstSourceIndex < 0 ||
            bar.LastSourceIndex < bar.FirstSourceIndex ||
            sc.VolumeAtPriceForBars == nullptr ||
            sc.TickSize <= 0.0)
        {
            return;
        }

        std::vector<PocLevel> levels;
        for (int sourceIndex = bar.FirstSourceIndex;
             sourceIndex <= bar.LastSourceIndex &&
                sourceIndex < sc.ArraySize;
             ++sourceIndex)
        {
            const unsigned int vapCount =
                sc.VolumeAtPriceForBars->GetSizeAtBarIndex(sourceIndex);
            for (unsigned int vapIndex = 0; vapIndex < vapCount; ++vapIndex)
            {
                const s_VolumeAtPriceV2* vap = nullptr;
                if (!sc.VolumeAtPriceForBars->GetVAPElementAtIndex(
                    sourceIndex, static_cast<int>(vapIndex), &vap, true) ||
                    vap == nullptr || vap->Volume <= 0.0)
                {
                    continue;
                }

                bool found = false;
                for (PocLevel& level : levels)
                {
                    if (level.PriceInTicks == vap->PriceInTicks)
                    {
                        level.Volume += vap->Volume;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    PocLevel level;
                    level.PriceInTicks = vap->PriceInTicks;
                    level.Volume = vap->Volume;
                    levels.push_back(level);
                }
            }
        }

        double bestVolume = 0.0;
        int bestPriceInTicks = 0;
        for (const PocLevel& level : levels)
        {
            if (level.Volume > bestVolume)
            {
                bestVolume = level.Volume;
                bestPriceInTicks = level.PriceInTicks;
            }
        }

        if (bestVolume > 0.0)
        {
            bar.PocPrice =
                static_cast<float>(bestPriceInTicks * sc.TickSize);
            bar.PocVolume = static_cast<float>(bestVolume);
        }
    }

    static bool BarIsUp(const ContextBar& bar)
    {
        return bar.Close >= bar.Open;
    }

    static float BarRange(const ContextBar& bar)
    {
        return MaxFloat(0.0f, bar.High - bar.Low);
    }

    static float BarBody(const ContextBar& bar)
    {
        const float body = bar.Close - bar.Open;
        return body < 0.0f ? -body : body;
    }

    static float AbsFloat(const float value)
    {
        return value < 0.0f ? -value : value;
    }

    static bool HasMeaningfulGap(const ContextBar& kept,
        const ContextBar& candidate)
    {
        static constexpr float MEANINGFUL_GAP_POINTS = 0.75f;
        static constexpr float TINY_BAR_POINTS = 0.75f;
        const float gap = AbsFloat(candidate.Open - kept.Close);
        const float candidateRange = BarRange(candidate);
        return gap >= MEANINGFUL_GAP_POINTS &&
            candidateRange > TINY_BAR_POINTS;
    }

    static bool IsTinyNoiseBar(const ContextBar& bar)
    {
        static constexpr float TINY_BODY_POINTS = 0.25f;
        static constexpr float TINY_RANGE_POINTS = 0.75f;
        return BarBody(bar) <= TINY_BODY_POINTS &&
            BarRange(bar) <= TINY_RANGE_POINTS;
    }

    static bool IsCompactSidewaysZone(const ContextBar& kept,
        const ContextBar& candidate)
    {
        static constexpr float MAX_ZONE_RANGE_POINTS = 3.25f;
        static constexpr float MAX_CANDIDATE_RANGE_POINTS = 2.25f;
        static constexpr float MAX_CANDIDATE_BODY_POINTS = 1.25f;
        const float combinedHigh = MaxFloat(kept.High, candidate.High);
        const float combinedLow = MinFloat(kept.Low, candidate.Low);
        const float combinedRange = MaxFloat(0.0f,
            combinedHigh - combinedLow);
        return combinedRange <= MAX_ZONE_RANGE_POINTS &&
            BarRange(candidate) <= MAX_CANDIDATE_RANGE_POINTS &&
            BarBody(candidate) <= MAX_CANDIDATE_BODY_POINTS;
    }

    static bool IsCleanSameDirectionContinuation(const ContextBar& kept,
        const ContextBar& candidate)
    {
        static constexpr float RETRACE_TOLERANCE_POINTS = 0.25f;
        const bool keptUp = BarIsUp(kept);
        if (keptUp != BarIsUp(candidate))
            return false;

        if (keptUp)
        {
            return candidate.Low >= kept.Low - RETRACE_TOLERANCE_POINTS &&
                (candidate.High >= kept.High ||
                    candidate.Close >= kept.Close);
        }

        return candidate.High <= kept.High + RETRACE_TOLERANCE_POINTS &&
            (candidate.Low <= kept.Low || candidate.Close <= kept.Close);
    }

    static bool ShouldPrototypeMerge(const ContextBar& kept,
        const ContextBar& candidate)
    {
        const bool keptUp = BarIsUp(kept);
        const bool candidateUp = BarIsUp(candidate);
        if (IsCleanSameDirectionContinuation(kept, candidate))
            return true;

        if (HasMeaningfulGap(kept, candidate))
            return false;

        const bool inside =
            candidate.High <= kept.High && candidate.Low >= kept.Low;
        if (inside && keptUp == candidateUp)
            return true;
        if (inside && IsTinyNoiseBar(candidate))
            return true;

        const float keptRange = BarRange(kept);
        const float candidateRange = BarRange(candidate);
        const bool smallCandidate =
            keptRange > 0.0f && candidateRange <= keptRange * 0.75f;

        if (keptUp == candidateUp)
            return true;

        static constexpr float STRUCTURE_TOLERANCE_POINTS = 0.50f;
        const bool candidateMakesNewHigh =
            candidate.High > kept.High + STRUCTURE_TOLERANCE_POINTS;
        const bool candidateMakesNewLow =
            candidate.Low < kept.Low - STRUCTURE_TOLERANCE_POINTS;
        if (keptUp != candidateUp &&
            (candidateMakesNewHigh || candidateMakesNewLow))
        {
            return false;
        }

        if (keptUp != candidateUp &&
            !candidateMakesNewHigh && !candidateMakesNewLow)
        {
            return IsTinyNoiseBar(candidate) ||
                IsCompactSidewaysZone(kept, candidate);
        }

        const bool candidateBreaksAgainstUp =
            keptUp && candidateMakesNewLow;
        const bool candidateBreaksAgainstDown =
            !keptUp && candidateMakesNewHigh;
        if (smallCandidate &&
            !candidateBreaksAgainstUp &&
            !candidateBreaksAgainstDown)
        {
            return true;
        }

        return false;
    }

    static bool ExplainPrototypeMerge(const ContextBar& kept,
        const ContextBar& candidate, SCString& reason)
    {
        const bool keptUp = BarIsUp(kept);
        const bool candidateUp = BarIsUp(candidate);
        if (IsCleanSameDirectionContinuation(kept, candidate))
        {
            reason = "MERGE: clean same-direction continuation";
            return true;
        }

        if (HasMeaningfulGap(kept, candidate))
        {
            reason = "KEEP: meaningful gap";
            return false;
        }

        const bool inside =
            candidate.High <= kept.High && candidate.Low >= kept.Low;
        if (inside && keptUp == candidateUp)
        {
            reason = "MERGE: inside/pause, no new useful information";
            return true;
        }
        if (inside && IsTinyNoiseBar(candidate))
        {
            reason = "MERGE: tiny opposite pause";
            return true;
        }

        const float keptRange = BarRange(kept);
        const float candidateRange = BarRange(candidate);
        const bool smallCandidate =
            keptRange > 0.0f && candidateRange <= keptRange * 0.75f;

        if (keptUp == candidateUp)
        {
            reason = "MERGE: same direction continuation";
            return true;
        }

        static constexpr float STRUCTURE_TOLERANCE_POINTS = 0.50f;
        const bool candidateMakesNewHigh =
            candidate.High > kept.High + STRUCTURE_TOLERANCE_POINTS;
        const bool candidateMakesNewLow =
            candidate.Low < kept.Low - STRUCTURE_TOLERANCE_POINTS;
        if (keptUp != candidateUp && candidateMakesNewHigh)
        {
            reason = candidateUp
                ? "KEEP: green swept above down leg high"
                : "KEEP: red rejected a new high";
            return false;
        }
        if (keptUp != candidateUp && candidateMakesNewLow)
        {
            reason = candidateUp
                ? "KEEP: green swept lower and reversed up"
                : "KEEP: red broke below up leg low";
            return false;
        }

        if (keptUp != candidateUp &&
            !candidateMakesNewHigh && !candidateMakesNewLow)
        {
            if (IsTinyNoiseBar(candidate))
            {
                reason = "MERGE: tiny opposite chop";
                return true;
            }
            if (IsCompactSidewaysZone(kept, candidate))
            {
                reason = "MERGE: compact sideways zone";
                return true;
            }
            reason = "KEEP: opposite chop starts directional bar";
            return false;
        }

        const bool candidateBreaksAgainstUp =
            keptUp && candidateMakesNewLow;
        const bool candidateBreaksAgainstDown =
            !keptUp && candidateMakesNewHigh;
        if (smallCandidate &&
            !candidateBreaksAgainstUp &&
            !candidateBreaksAgainstDown)
        {
            reason = "MERGE: small opposite bar, no meaningful extreme";
            return true;
        }

        if (candidateBreaksAgainstUp)
            reason = "KEEP: made lower low against prior up bar";
        else if (candidateBreaksAgainstDown)
            reason = "KEEP: made higher high against prior down bar";
        else
            reason = "KEEP: possible structure change";
        return false;
    }

    static bool IsPauseRelativeToPrevious(const ContextBar& previous,
        const ContextBar& candidate)
    {
        return candidate.High <= previous.High && candidate.Low >= previous.Low;
    }

    static int FindContextIndexForSourceIndex(
        const std::vector<ContextBar>& bars, const int sourceIndex)
    {
        if (bars.empty())
            return -1;
        if (sourceIndex < 0)
            return -1;

        int bestIndex = 0;
        for (int index = 0; index < static_cast<int>(bars.size()); ++index)
        {
            const ContextBar& bar = bars[index];
            if (bar.FirstSourceIndex < 0 || bar.LastSourceIndex < 0)
                continue;
            if (sourceIndex >= bar.FirstSourceIndex &&
                sourceIndex <= bar.LastSourceIndex)
            {
                return index;
            }
            if (bar.LastSourceIndex <= sourceIndex)
                bestIndex = index;
            else if (sourceIndex < bar.FirstSourceIndex)
                return bestIndex;
        }

        return ClampInt(bestIndex, 0, static_cast<int>(bars.size()) - 1);
    }

    static int ResolveVisibleFocusIndex(SCStudyInterfaceRef sc,
        const int outputCount)
    {
        if (outputCount <= 0)
            return -1;

        const int visibleLast = sc.IndexOfLastVisibleBar;
        if (visibleLast >= 0 && visibleLast < outputCount)
            return visibleLast;

        const int activeIndex = static_cast<int>(sc.ActiveToolIndex);
        if (activeIndex >= 0 && activeIndex < outputCount)
            return activeIndex;

        return outputCount - 1;
    }

    static int OutputCountForSourceBars(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars)
    {
        return MinInt(static_cast<int>(sourceBars.size()),
            MaxInt(1, maxOutputBars));
    }

    static int SourceVectorIndexForOutputIndex(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int outputIndex)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || outputIndex < 0 ||
            outputIndex >= outputCount)
        {
            return -1;
        }

        return static_cast<int>(sourceBars.size()) - outputCount + outputIndex;
    }

    static int ResolveOutputIndexFromChartIndex(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int chartIndex)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || chartIndex < 0)
            return -1;

        if (chartIndex < outputCount)
            return chartIndex;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        if (first < 0)
            return -1;

        const int vectorIndex = FindContextIndexForSourceIndex(sourceBars,
            chartIndex);
        const int mappedOutput = vectorIndex - first;
        if (mappedOutput >= 0 && mappedOutput < outputCount)
            return mappedOutput;

        return -1;
    }

    static int DateForOutputIndex(const std::vector<ContextBar>& sourceBars,
        const int maxOutputBars, const int outputIndex)
    {
        const int sourceVectorIndex = SourceVectorIndexForOutputIndex(
            sourceBars, maxOutputBars, outputIndex);
        if (sourceVectorIndex < 0 ||
            sourceVectorIndex >= static_cast<int>(sourceBars.size()))
        {
            return 0;
        }

        return sourceBars[sourceVectorIndex].DateTime.GetDate();
    }

    static int PixelChartIndexForOutputIndex(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int outputIndex)
    {
        // On this custom chart Sierra's visible/pixel helpers still map in the
        // underlying source-bar domain. Passing the output index made
        // BarIndexToXPixelCoordinate return huge negative X values and forced
        // SHOW into the stale pixel-held branch.
        const int sourceVectorIndex = SourceVectorIndexForOutputIndex(
            sourceBars, maxOutputBars, outputIndex);
        if (sourceVectorIndex < 0 ||
            sourceVectorIndex >= static_cast<int>(sourceBars.size()))
            return -1;

        const ContextBar& bar = sourceBars[sourceVectorIndex];
        if (bar.LastSourceIndex >= 0)
            return bar.LastSourceIndex;
        return bar.FirstSourceIndex;
    }

    static int ResolveRightVisibleOutputIndexFromPixels(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int activeOutputIndex, int& leftPixel, int& rightPixel,
        int& rightEdgeXPixel, int& activeXPixel, int& lastOutputXPixel,
        int& scanHits)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        leftPixel = -1;
        rightPixel = -1;
        rightEdgeXPixel = -1;
        activeXPixel = -1;
        lastOutputXPixel = -1;
        scanHits = 0;
        if (outputCount <= 0 || sc.BarIndexToXPixelCoordinate == nullptr)
            return -1;

        leftPixel = sc.StudyRegionLeftCoordinate;
        rightPixel = sc.StudyRegionRightCoordinate;
        if (rightPixel <= leftPixel)
        {
            leftPixel = sc.ChartRegion1LeftCoordinate;
            rightPixel = sc.ChartRegion1RightCoordinate;
        }
        if (rightPixel <= leftPixel)
            return -1;

        const int leftGuard = leftPixel - 24;
        const int rightGuard = rightPixel + 120;
        const int activeChartIndex = PixelChartIndexForOutputIndex(sourceBars,
            maxOutputBars, activeOutputIndex);
        if (activeOutputIndex >= 0 && activeOutputIndex < outputCount &&
            activeChartIndex >= 0)
        {
            activeXPixel = sc.BarIndexToXPixelCoordinate(activeChartIndex);
        }
        const int lastChartIndex = PixelChartIndexForOutputIndex(sourceBars,
            maxOutputBars, outputCount - 1);
        if (lastChartIndex >= 0)
            lastOutputXPixel = sc.BarIndexToXPixelCoordinate(lastChartIndex);

        int scanStart = 0;
        int scanEnd = outputCount - 1;
        if (activeXPixel >= leftGuard && activeXPixel <= rightGuard)
        {
            // ActiveToolIndex follows the visible chart, but it also changes on
            // hover. Use it only to bound the pixel scan, never as the through
            // bar, so mouse movement cannot move the SHOW window.
            scanStart = MaxInt(0, activeOutputIndex - 1000);
            scanEnd = MinInt(outputCount - 1, activeOutputIndex + 1000);
        }

        int bestOutputIndex = -1;
        int bestXPixel = leftGuard - 1000000;
        for (int out = scanStart; out <= scanEnd; ++out)
        {
            const int chartIndex = PixelChartIndexForOutputIndex(sourceBars,
                maxOutputBars, out);
            if (chartIndex < 0)
                continue;

            const int x = sc.BarIndexToXPixelCoordinate(chartIndex);
            if (x < leftGuard || x > rightGuard)
                continue;

            ++scanHits;
            if (x > bestXPixel ||
                (x == bestXPixel && out > bestOutputIndex))
            {
                bestOutputIndex = out;
                bestXPixel = x;
            }
        }

        if (bestOutputIndex < 0)
            return -1;

        rightEdgeXPixel = bestXPixel;
        return bestOutputIndex;
    }

    static int DateTimeToHHMM(SCStudyInterfaceRef sc, const SCDateTime& value)
    {
        (void)sc;
        const int hour = value.GetHour();
        const int minute = value.GetMinute();
        if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
            return -1;
        return hour * 100 + minute;
    }

    static int FindAutoReviewStartIndex(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int startHHMM)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0)
            return -1;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        const int clampedHHMM = ClampInt(startHHMM, 0, 2359);
        for (int out = 0; out < outputCount; ++out)
        {
            const int hhmm = DateTimeToHHMM(sc, sourceBars[first + out].DateTime);
            if (hhmm >= 0 && hhmm >= clampedHHMM)
                return out;
        }

        return 0;
    }

    static int FindReviewStartIndexOnDate(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int startHHMM, const int preferredDate)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0)
            return -1;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        const int clampedHHMM = ClampInt(startHHMM, 0, 2359);
        if (preferredDate > 0)
        {
            int firstOnDate = -1;
            for (int out = 0; out < outputCount; ++out)
            {
                const ContextBar& bar = sourceBars[first + out];
                if (bar.DateTime.GetDate() != preferredDate)
                    continue;
                if (firstOnDate < 0)
                    firstOnDate = out;
                const int hhmm = DateTimeToHHMM(sc, bar.DateTime);
                if (hhmm >= 0 && hhmm >= clampedHHMM)
                    return out;
            }
            if (firstOnDate >= 0)
                return firstOnDate;
        }

        const int latestDate = sourceBars.back().DateTime.GetDate();
        if (latestDate > 0)
        {
            int firstOnLatestDate = -1;
            for (int out = 0; out < outputCount; ++out)
            {
                const ContextBar& bar = sourceBars[first + out];
                if (bar.DateTime.GetDate() != latestDate)
                    continue;
                if (firstOnLatestDate < 0)
                    firstOnLatestDate = out;
                const int hhmm = DateTimeToHHMM(sc, bar.DateTime);
                if (hhmm >= 0 && hhmm >= clampedHHMM)
                    return out;
            }
            if (firstOnLatestDate >= 0)
                return firstOnLatestDate;
        }

        return FindAutoReviewStartIndex(sc, sourceBars, maxOutputBars,
            startHHMM);
    }

    static int FindOutputIndexAtOrBeforeDateTime(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const SCDateTime& targetDateTime, const int preferredDate)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || targetDateTime.IsUnset())
            return -1;

        const int64_t targetMs = targetDateTime.ToUNIXTimeInMilliseconds();
        if (targetMs <= 0)
            return -1;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        int best = -1;
        for (int out = 0; out < outputCount; ++out)
        {
            const ContextBar& bar = sourceBars[first + out];
            if (preferredDate > 0 && bar.DateTime.GetDate() != preferredDate)
                continue;

            const int64_t barMs = bar.DateTime.ToUNIXTimeInMilliseconds();
            if (barMs <= targetMs)
                best = out;
            else if (best >= 0)
                break;
        }

        return best;
    }

    static int ResolvePreviewReferenceDate(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (sc.IsReplayRunning() &&
            !sc.CurrentDateTimeForReplay.IsUnset())
        {
            const int replayDate = sc.CurrentDateTimeForReplay.GetDate();
            if (replayDate > 0)
                return replayDate;
        }

        const int visibleLast = sc.IndexOfLastVisibleBar;
        if (visibleLast >= 0)
        {
            const int resolvedVisible = ResolveOutputIndexFromChartIndex(
                sourceBars, maxOutputBars, visibleLast);
            const int date = DateForOutputIndex(sourceBars, maxOutputBars,
                resolvedVisible);
            if (date > 0)
                return date;
        }

        if (outputCount > 0 && !sourceBars.empty())
            return sourceBars.back().DateTime.GetDate();

        return 0;
    }

    static int ResolvePreviewThroughIndex(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int fallbackIndex)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0)
            return -1;

        const int activeIndex = static_cast<int>(sc.ActiveToolIndex);
        if (activeIndex > 0)
        {
            const int resolvedActive = ResolveOutputIndexFromChartIndex(
                sourceBars, maxOutputBars, activeIndex);
            if (resolvedActive >= 0 && resolvedActive < outputCount)
                return resolvedActive;
        }

        const int visibleLast = sc.IndexOfLastVisibleBar;
        if (visibleLast >= 0)
        {
            const int resolvedVisible = ResolveOutputIndexFromChartIndex(
                sourceBars, maxOutputBars, visibleLast);
            if (resolvedVisible >= 0 && resolvedVisible < outputCount)
                return resolvedVisible;
        }

        return ClampInt(fallbackIndex, 0, outputCount - 1);
    }

    static int SourceIndexForOutputIndex(
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int outputIndex)
    {
        const int sourceVectorIndex = SourceVectorIndexForOutputIndex(
            sourceBars, maxOutputBars, outputIndex);
        if (sourceVectorIndex < 0 ||
            sourceVectorIndex >= static_cast<int>(sourceBars.size()))
        {
            return -1;
        }

        return sourceBars[sourceVectorIndex].LastSourceIndex;
    }

    static void StartAutoReview(SCStudyInterfaceRef sc, RuntimeState& state,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int startHHMM)
    {
        state.AutoReviewActive = true;
        state.AutoReviewIndex = FindAutoReviewStartIndex(sc, sourceBars,
            maxOutputBars, startHHMM);
        state.AutoReviewLastStepMs = NowUnixMs();
        state.LastAutoReviewLoggedIndex = -1;
        state.ManualMergeSessionActive = true;
        state.ManualMergeAnchorSourceIndex =
            SourceIndexForOutputIndex(sourceBars, maxOutputBars,
                state.AutoReviewIndex);
        state.ManualMergeFocusSourceIndex = state.ManualMergeAnchorSourceIndex;
        state.LastEvaluatedMergeSourceIndex =
            state.ManualMergeAnchorSourceIndex;
    }

    static int ApplyPrototypeMergeWindow(std::vector<ContextBar>& bars,
        const int focusIndex, const int unmergedRecentBars)
    {
        if (bars.empty() || focusIndex < 0 ||
            focusIndex >= static_cast<int>(bars.size()) ||
            unmergedRecentBars <= 0)
        {
            return -1;
        }

        const int protectedStart = ClampInt(focusIndex - unmergedRecentBars,
            0,
            static_cast<int>(bars.size()) - 1);
        if (protectedStart <= 1)
            return protectedStart;

        int keptIndex = -1;
        for (int index = 0; index < protectedStart; ++index)
        {
            bars[index].MergeMark = 0;
            if (keptIndex < 0 ||
                !ShouldPrototypeMerge(bars[keptIndex], bars[index]))
            {
                keptIndex = index;
            }
            else
            {
                bars[index].MergeMark = 1;
                if (IsPauseRelativeToPrevious(bars[keptIndex], bars[index]))
                    bars[index].PauseBars = MaxInt(1, bars[index].PauseBars);
            }
        }

        for (int index = protectedStart;
             index < static_cast<int>(bars.size()); ++index)
        {
            bars[index].MergeMark = 0;
        }

        return protectedStart;
    }

    static int ApplyStepMergeDecision(std::vector<ContextBar>& bars,
        const int evaluatedSourceIndex, SCString& reason,
        int& decision)
    {
        decision = 0;
        if (bars.empty() || evaluatedSourceIndex < 0)
            return -1;

        const int evaluatedIndex =
            FindContextIndexForSourceIndex(bars, evaluatedSourceIndex);
        if (evaluatedIndex <= 0 ||
            evaluatedIndex >= static_cast<int>(bars.size()))
        {
            return -1;
        }

        reason.Clear();
        const bool merge = ExplainPrototypeMerge(
            bars[evaluatedIndex - 1], bars[evaluatedIndex], reason);
        decision = merge ? 1 : 0;
        bars[evaluatedIndex].MergeMark = decision;
        if (merge &&
            IsPauseRelativeToPrevious(bars[evaluatedIndex - 1],
                bars[evaluatedIndex]))
        {
            bars[evaluatedIndex].PauseBars =
                MaxInt(1, bars[evaluatedIndex].PauseBars);
        }

        return evaluatedIndex;
    }

    static bool ShouldMergeLearnedContext(const ContextBar& active,
        const ContextBar& candidate)
    {
        const bool inside =
            candidate.High <= active.High && candidate.Low >= active.Low;
        if (inside)
            return true;

        const bool activeUp = BarIsUp(active);
        const bool candidateUp = BarIsUp(candidate);
        if (activeUp == candidateUp)
            return true;

        if (activeUp)
            return candidate.Low >= active.Low;

        return candidate.High <= active.High;
    }

    // SHOW-mode uses the swing-truth rule set: compress pauses/noise, but split
    // opposite bars that make a new high/low so failed breakouts and failed
    // breakdowns stay visible on the DOM.
    static bool ShouldShowRuleMerge(const ContextBar& kept,
        const ContextBar& candidate)
    {
        return ShouldPrototypeMerge(kept, candidate);
    }

    static void BuildShowMergedBars(const std::vector<ContextBar>& sourceBars,
        const int maxOutputBars, const int throughOutputIndex,
        const int rawTailBars, std::vector<ContextBar>& mergedBars,
        int& mergeBoundaryIndex)
    {
        mergedBars.clear();
        mergeBoundaryIndex = -1;

        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || throughOutputIndex < 0)
            return;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        const int clampedThrough = ClampInt(throughOutputIndex, 0,
            outputCount - 1);
        const int rawTailStart = MaxInt(0, clampedThrough -
            MaxInt(0, rawTailBars) + 1);

        for (int out = 0; out <= clampedThrough; ++out)
        {
            const ContextBar& source = sourceBars[first + out];
            if (out >= rawTailStart)
            {
                if (mergeBoundaryIndex < 0)
                    mergeBoundaryIndex = static_cast<int>(mergedBars.size());
                mergedBars.push_back(source);
                continue;
            }

            if (mergedBars.empty() ||
                !ShouldShowRuleMerge(mergedBars.back(), source))
            {
                mergedBars.push_back(source);
            }
            else
            {
                MergeContextBars(mergedBars.back(), source);
                mergedBars.back().MergeMark = 1;
            }
        }

        if (mergeBoundaryIndex < 0)
            mergeBoundaryIndex = static_cast<int>(mergedBars.size()) - 1;
    }

    static void BuildShowMergedBarsRange(
        const std::vector<ContextBar>& sourceBars,
        const int maxOutputBars, const int startOutputIndex,
        const int throughOutputIndex, const int rawTailBars,
        std::vector<ContextBar>& mergedBars, int& mergeBoundaryIndex)
    {
        mergedBars.clear();
        mergeBoundaryIndex = -1;

        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || throughOutputIndex < 0)
            return;

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        const int start = ClampInt(startOutputIndex, 0, outputCount - 1);
        const int through = ClampInt(throughOutputIndex, start,
            outputCount - 1);
        const int rawTailStart = MaxInt(start, through -
            MaxInt(0, rawTailBars) + 1);

        for (int out = start; out <= through; ++out)
        {
            const ContextBar& source = sourceBars[first + out];
            if (out >= rawTailStart)
            {
                if (mergeBoundaryIndex < 0)
                    mergeBoundaryIndex = static_cast<int>(mergedBars.size());
                mergedBars.push_back(source);
                continue;
            }

            if (mergedBars.empty() ||
                !ShouldShowRuleMerge(mergedBars.back(), source))
            {
                mergedBars.push_back(source);
            }
            else
            {
                MergeContextBars(mergedBars.back(), source);
                mergedBars.back().MergeMark = 1;
            }
        }

        if (mergeBoundaryIndex < 0)
            mergeBoundaryIndex = static_cast<int>(mergedBars.size()) - 1;
    }

    static void BuildContextBars(SCStudyInterfaceRef sc, const int seconds,
        const int maxSourceBars, std::vector<ContextBar>& bars)
    {
        bars.clear();
        if (sc.ArraySize <= 0)
            return;

        const int clampedSeconds = ClampInt(seconds, 1, 300);
        const int64_t bucketMs =
            static_cast<int64_t>(clampedSeconds) * 1000LL;
        const int startIndex = MaxInt(0, sc.ArraySize - maxSourceBars);

        int64_t currentBucket = INT64_MIN;
        for (int sourceIndex = startIndex; sourceIndex < sc.ArraySize;
             ++sourceIndex)
        {
            if (!SourceBarIsUsable(sc, sourceIndex))
                continue;

            const int64_t sourceMs =
                sc.BaseDateTimeIn[sourceIndex].ToUNIXTimeInMilliseconds();
            const int64_t bucketStart = (sourceMs / bucketMs) * bucketMs;

            if (bars.empty() || bucketStart != currentBucket)
            {
                ContextBar newBar;
                newBar.BucketStartMs = bucketStart;
                bars.push_back(newBar);
                currentBucket = bucketStart;
            }

            AddSourceBarToContextBar(sc, sourceIndex, bars.back());
        }
    }

    static void WriteMergePreviewBar(FILE* file, const char type,
        const int index, const ContextBar& bar)
    {
        if (file == nullptr)
            return;

        fprintf(file,
            "%c|%d|%lld|%.8f|%.8f|%.8f|%.8f|%d|%d|%d|%d|%d|%.2f|%.2f|%.2f|%.8f|%.2f\n",
            type,
            index,
            static_cast<long long>(bar.DateTime.ToUNIXTimeInMilliseconds()),
            bar.Open,
            bar.High,
            bar.Low,
            bar.Close,
            bar.FirstSourceIndex,
            bar.LastSourceIndex,
            bar.SourceBars,
            bar.PauseBars,
            bar.MergeMark,
            bar.Volume,
            bar.BidVolume,
            bar.AskVolume,
            bar.PocPrice,
            bar.PocVolume);
    }

    struct MergePreviewTraceContext
    {
        int RequestedShowBarsFromStart = -1;
        int EffectiveShowBarsFromStart = -1;
        int ShowDriverMode = -1;
        int ShowThroughOffsetBars = 0;
        int VisibleFirstRawIndex = -1;
        int VisibleFirstOutputIndex = -1;
        int VisibleLastRawIndex = -1;
        int VisibleLastOutputIndex = -1;
        int PixelRightOutputIndex = -1;
        int PixelRightX = -1;
        int PixelActiveX = -1;
        int PixelLastOutputX = -1;
        int PixelScanHits = 0;
        int PixelLeft = -1;
        int PixelRight = -1;
        int ReplayStatus = 0;
        int ReplayHHMM = -1;
        int ReplayOutputIndex = -1;
        int ActiveBaseOutputIndex = -1;
        int LookbackAnchorOutputIndex = -1;
        int VisibleBaseOutputIndex = -1;
        int PointerEventType = 0;
        int SierraArraySize = -1;
        int SierraOutArraySize = -1;
    };

    static void WriteMergePreviewSnapshot(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const int seconds, const int startHHMM, const int preferredDate,
        const int throughOutputIndex, const int throughHHMM,
        const int showBarsFromStart, const int showKeepRecentRawBars,
        const int activeRawIndex, const int activeOutputIndex,
        const char* throughSource,
        const MergePreviewTraceContext& trace)
    {
        const int outputCount = OutputCountForSourceBars(sourceBars,
            maxOutputBars);
        if (outputCount <= 0 || throughOutputIndex < 0)
        {
            SCString dbg;
            dbg.Format("SHOW-WRITE skip: outputCount=%d through=%d (guard)",
                outputCount, throughOutputIndex);
            AppendShowDebug(dbg.GetChars());
            return;
        }

        CreateDirectoryA("D:\\Sierra\\SierraChart\\ACS_Source\\logs", nullptr);
        CreateDirectoryA(TRAINING_LOG_DIR, nullptr);

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        if (first < 0)
            return;

        const int requestedAnchor = FindReviewStartIndexOnDate(sc, sourceBars,
            maxOutputBars, startHHMM, preferredDate);
        int through = ClampInt(throughOutputIndex, 0, outputCount - 1);
        const bool liveThroughSource = throughSource != nullptr &&
            strncmp(throughSource, "live-", 5) == 0;
        const int requestedWindowBars = liveThroughSource
            ? LIVE_RAW_HISTORY_BARS
            : MaxInt(1, showBarsFromStart);
        const int start = showBarsFromStart > 0 || liveThroughSource
            ? MaxInt(0, through - requestedWindowBars + 1)
            : requestedAnchor;
        if (showBarsFromStart <= 0)
        {
            through = ClampInt(throughOutputIndex, MaxInt(0, start),
                outputCount - 1);
        }
        const int previewBarsToSend = liveThroughSource
            ? LIVE_RAW_HISTORY_BARS
            : 180;
        const int rawStart = MaxInt(MaxInt(0, start),
            through - previewBarsToSend + 1);

        std::vector<ContextBar> mergedBars;
        int boundaryIndex = -1;
        const int rawWindowCount = through >= start ? through - start + 1 : 0;
        (void)rawWindowCount;
        // SHOW testing should receive the fewest truthful bars. LIVE keeps the
        // newest/forming bar raw so the DOM can show what is happening now;
        // once the next bar starts, the old current bar can merge normally.
        const int requestedRawTailBars = liveThroughSource ? 1 : 0;
        const int rawTailBars = ClampInt(requestedRawTailBars, 0,
            MaxInt(0, rawWindowCount));
        BuildShowMergedBarsRange(sourceBars, maxOutputBars, start, through,
            rawTailBars, mergedBars, boundaryIndex);
        const int pocBarCount = static_cast<int>(mergedBars.size()) -
            (liveThroughSource && !mergedBars.empty() ? 1 : 0);
        for (int pocIndex = 0; pocIndex < pocBarCount; ++pocIndex)
            AssignVolumePocFromSourceRange(sc, mergedBars[pocIndex]);
        if (liveThroughSource && !mergedBars.empty())
        {
            ContextBar& currentLiveBar = mergedBars.back();
            currentLiveBar.PocPrice = 0.0f;
            currentLiveBar.PocVolume = 0.0f;
        }
        const int mergedStart = MaxInt(0,
            static_cast<int>(mergedBars.size()) - previewBarsToSend);

        const bool esPreview = IsEsLikeSymbol(sc.Symbol.GetChars());
        const char* mergePreviewPath =
            esPreview ? MERGE_PREVIEW_ES_PATH : MERGE_PREVIEW_PATH;
        const char* mergePreviewTempPath = esPreview
            ? MERGE_PREVIEW_ES_TEMP_PATH : MERGE_PREVIEW_TEMP_PATH;

        FILE* file = nullptr;
        if (fopen_s(&file, mergePreviewTempPath, "wb") != 0 ||
            file == nullptr)
        {
            SCString dbg;
            dbg.Format("SHOW-WRITE fopen FAIL: temp=%s (check folder/perms)",
                mergePreviewTempPath);
            (void)dbg;
            return;
        }

        const int rawCount = through >= rawStart ? through - rawStart + 1 : 0;
        const int mergedCount = static_cast<int>(mergedBars.size()) -
            mergedStart;
        const SCString nowText = sc.FormatDateTimeMS(
            sourceBars[first + through].DateTime);
        const SCString firstRawText = sc.FormatDateTimeMS(
            sourceBars[first + rawStart].DateTime);
        const int rawFirstSourceIndex = sourceBars[first + rawStart].
            FirstSourceIndex;
        const int rawLastSourceIndex = sourceBars[first + through].
            LastSourceIndex;
        fprintf(file, "H|%s|%s|%d|%d|%d|%d|%d|%s\n",
            MERGE_PROTOCOL_TAG,
            sc.Symbol.GetChars(),
            seconds,
            startHHMM,
            rawCount,
            mergedCount,
            boundaryIndex,
            nowText.GetChars());
        fprintf(file,
            "D|studyBuild|%s|protocol|%s|throughSource|%s|"
            "showBarsFromStart|%d|requestedShowBarsFromStart|%d|"
            "effectiveShowBarsFromStart|%d|showDriverMode|%d|"
            "showThroughOffsetBars|%d|throughHHMM|%d|"
            "preferredDate|%d|seconds|%d|sierraArraySize|%d|"
            "sierraOutArraySize|%d|outputCount|%d|startIdx|%d|"
            "throughIdx|%d|rawStart|%d|rawCount|%d|rawFirstSrc|%d|"
            "rawLastSrc|%d|mergedSize|%d|mergedStart|%d|"
            "mergedCount|%d|boundaryIndex|%d|rawTailBars|%d|"
            "showKeepRecentRawBars|%d|mergeRule|swing-truth-v6-same-dir-continuation|"
            "activeRaw|%d|activeOut|%d|activeBase|%d|"
            "lookbackAnchor|%d|visibleBase|%d|pointerEvent|%d|"
            "visibleFirstRaw|%d|visibleFirstOut|%d|visibleLastRaw|%d|"
            "visibleLastOut|%d|pixelRightOut|%d|pixelRightX|%d|"
            "pixelActiveX|%d|pixelLastX|%d|pixelHits|%d|"
            "pixelLeft|%d|pixelRight|%d|replayStatus|%d|replayHHMM|%d|"
            "replayOut|%d|firstRaw|%s|lastRaw|%s\n",
            BUILD,
            MERGE_PROTOCOL_TAG,
            throughSource != nullptr ? throughSource : "",
            showBarsFromStart,
            trace.RequestedShowBarsFromStart,
            trace.EffectiveShowBarsFromStart,
            trace.ShowDriverMode,
            trace.ShowThroughOffsetBars,
            throughHHMM,
            preferredDate,
            seconds,
            trace.SierraArraySize,
            trace.SierraOutArraySize,
            outputCount,
            start,
            through,
            rawStart,
            rawCount,
            rawFirstSourceIndex,
            rawLastSourceIndex,
            static_cast<int>(mergedBars.size()),
            mergedStart,
            mergedCount,
            boundaryIndex,
            rawTailBars,
            showKeepRecentRawBars,
            activeRawIndex,
            activeOutputIndex,
            trace.ActiveBaseOutputIndex,
            trace.LookbackAnchorOutputIndex,
            trace.VisibleBaseOutputIndex,
            trace.PointerEventType,
            trace.VisibleFirstRawIndex,
            trace.VisibleFirstOutputIndex,
            trace.VisibleLastRawIndex,
            trace.VisibleLastOutputIndex,
            trace.PixelRightOutputIndex,
            trace.PixelRightX,
            trace.PixelActiveX,
            trace.PixelLastOutputX,
            trace.PixelScanHits,
            trace.PixelLeft,
            trace.PixelRight,
            trace.ReplayStatus,
            trace.ReplayHHMM,
            trace.ReplayOutputIndex,
            firstRawText.GetChars(),
            nowText.GetChars());

        int rawIndex = 0;
        for (int out = rawStart; out <= through; ++out)
            WriteMergePreviewBar(file, 'R', rawIndex++,
                sourceBars[first + out]);

        int mergedIndex = 0;
        for (int out = mergedStart;
             out < static_cast<int>(mergedBars.size()); ++out)
        {
            WriteMergePreviewBar(file, 'M', mergedIndex++, mergedBars[out]);
        }

        fclose(file);

        FILE* stateFile = nullptr;
        if (ENABLE_STATE_FILE &&
            fopen_s(&stateFile, SHOW_STATE_PATH, "wb") == 0 &&
            stateFile != nullptr)
        {
            fprintf(stateFile, "build=%s\n", BUILD);
            fprintf(stateFile, "protocol=%s\n", MERGE_PROTOCOL_TAG);
            fprintf(stateFile, "symbol=%s\n", sc.Symbol.GetChars());
            fprintf(stateFile, "seconds=%d\n", seconds);
            fprintf(stateFile, "startHHMM=%d\n", startHHMM);
            fprintf(stateFile, "throughHHMM=%d\n", throughHHMM);
            fprintf(stateFile, "showBarsFromStart=%d\n", showBarsFromStart);
            fprintf(stateFile, "requestedShowBarsFromStart=%d\n",
                trace.RequestedShowBarsFromStart);
            fprintf(stateFile, "effectiveShowBarsFromStart=%d\n",
                trace.EffectiveShowBarsFromStart);
            fprintf(stateFile, "showDriverMode=%d\n",
                trace.ShowDriverMode);
            fprintf(stateFile, "showThroughOffsetBars=%d\n",
                trace.ShowThroughOffsetBars);
            fprintf(stateFile, "preferredDate=%d\n", preferredDate);
            fprintf(stateFile, "activeRawIndex=%d\n", activeRawIndex);
            fprintf(stateFile, "activeOutputIndex=%d\n", activeOutputIndex);
            fprintf(stateFile, "activeBaseOutputIndex=%d\n",
                trace.ActiveBaseOutputIndex);
            fprintf(stateFile, "lookbackAnchorOutputIndex=%d\n",
                trace.LookbackAnchorOutputIndex);
            fprintf(stateFile, "visibleBaseOutputIndex=%d\n",
                trace.VisibleBaseOutputIndex);
            fprintf(stateFile, "pointerEventType=%d\n",
                trace.PointerEventType);
            fprintf(stateFile, "visibleFirstRawIndex=%d\n",
                trace.VisibleFirstRawIndex);
            fprintf(stateFile, "visibleFirstOutputIndex=%d\n",
                trace.VisibleFirstOutputIndex);
            fprintf(stateFile, "visibleLastRawIndex=%d\n",
                trace.VisibleLastRawIndex);
            fprintf(stateFile, "visibleLastOutputIndex=%d\n",
                trace.VisibleLastOutputIndex);
            fprintf(stateFile, "pixelRightOutputIndex=%d\n",
                trace.PixelRightOutputIndex);
            fprintf(stateFile, "pixelRightX=%d\n", trace.PixelRightX);
            fprintf(stateFile, "pixelActiveX=%d\n", trace.PixelActiveX);
            fprintf(stateFile, "pixelLastOutputX=%d\n",
                trace.PixelLastOutputX);
            fprintf(stateFile, "pixelScanHits=%d\n", trace.PixelScanHits);
            fprintf(stateFile, "pixelLeft=%d\n", trace.PixelLeft);
            fprintf(stateFile, "pixelRight=%d\n", trace.PixelRight);
            fprintf(stateFile, "replayStatus=%d\n", trace.ReplayStatus);
            fprintf(stateFile, "replayHHMM=%d\n", trace.ReplayHHMM);
            fprintf(stateFile, "replayOutputIndex=%d\n",
                trace.ReplayOutputIndex);
            fprintf(stateFile, "sierraArraySize=%d\n",
                trace.SierraArraySize);
            fprintf(stateFile, "sierraOutArraySize=%d\n",
                trace.SierraOutArraySize);
            fprintf(stateFile, "throughSource=%s\n",
                throughSource != nullptr ? throughSource : "");
            fprintf(stateFile, "outputCount=%d\n", outputCount);
            fprintf(stateFile, "startIdx=%d\n", start);
            fprintf(stateFile, "throughIdx=%d\n", through);
            fprintf(stateFile, "domWindowStartLineIdx=%d\n", start);
            fprintf(stateFile, "domWindowEndLineIdx=%d\n", through);
            fprintf(stateFile, "domWindowLinePaddingSeconds=%.3f\n",
                seconds * 0.5);
            fprintf(stateFile, "rawStart=%d\n", rawStart);
            fprintf(stateFile, "rawCount=%d\n", rawCount);
            fprintf(stateFile, "rawFirstSourceIndex=%d\n",
                rawFirstSourceIndex);
            fprintf(stateFile, "rawLastSourceIndex=%d\n",
                rawLastSourceIndex);
            fprintf(stateFile, "mergedSize=%d\n",
                static_cast<int>(mergedBars.size()));
            fprintf(stateFile, "mergedStart=%d\n", mergedStart);
            fprintf(stateFile, "mergedCount=%d\n", mergedCount);
            fprintf(stateFile, "boundaryIndex=%d\n", boundaryIndex);
            fprintf(stateFile, "rawTailBars=%d\n", rawTailBars);
            fprintf(stateFile, "showKeepRecentRawBars=%d\n",
                showKeepRecentRawBars);
            fprintf(stateFile, "mergeRule=swing-truth-v6-same-dir-continuation\n");
            fprintf(stateFile, "firstRaw=%s\n", firstRawText.GetChars());
            fprintf(stateFile, "lastRaw=%s\n", nowText.GetChars());
            fprintf(stateFile, "\nRAW\n");
            int stateRawIndex = 0;
            for (int out = rawStart; out <= through; ++out)
            {
                const ContextBar& bar = sourceBars[first + out];
                const SCString barTime = sc.FormatDateTimeMS(bar.DateTime);
                fprintf(stateFile,
                    "%d|out=%d|%s|O=%.8f|H=%.8f|L=%.8f|C=%.8f|src=%d-%d|bars=%d|pause=%d|merge=%d|vol=%.2f|bidVol=%.2f|askVol=%.2f\n",
                    stateRawIndex++,
                    out,
                    barTime.GetChars(),
                    bar.Open,
                    bar.High,
                    bar.Low,
                    bar.Close,
                    bar.FirstSourceIndex,
                    bar.LastSourceIndex,
                    bar.SourceBars,
                    bar.PauseBars,
                    bar.MergeMark,
                    bar.Volume,
                    bar.BidVolume,
                    bar.AskVolume);
            }
            fprintf(stateFile, "\nMERGED\n");
            int stateMergedIndex = 0;
            for (int out = mergedStart;
                 out < static_cast<int>(mergedBars.size()); ++out)
            {
                const ContextBar& bar = mergedBars[out];
                const SCString barTime = sc.FormatDateTimeMS(bar.DateTime);
                fprintf(stateFile,
                    "%d|mergedOut=%d|%s|O=%.8f|H=%.8f|L=%.8f|C=%.8f|src=%d-%d|bars=%d|pause=%d|merge=%d|vol=%.2f|bidVol=%.2f|askVol=%.2f\n",
                    stateMergedIndex++,
                    out,
                    barTime.GetChars(),
                    bar.Open,
                    bar.High,
                    bar.Low,
                    bar.Close,
                    bar.FirstSourceIndex,
                    bar.LastSourceIndex,
                    bar.SourceBars,
                    bar.PauseBars,
                    bar.MergeMark,
                    bar.Volume,
                    bar.BidVolume,
                    bar.AskVolume);
            }
            fclose(stateFile);
        }

        // Preferred path: atomic replace. This succeeds even while a reader has
        // the target open IF the reader opened it with FILE_SHARE_DELETE.
        const BOOL renamed = MoveFileExA(mergePreviewTempPath,
            mergePreviewPath,
            MOVEFILE_REPLACE_EXISTING);
        const DWORD renameError = renamed ? ERROR_SUCCESS : GetLastError();

        // Fallback: if the rename was blocked (e.g. AV lock or a transient
        // handle), copy the temp over the target directly so the feed still
        // advances instead of silently freezing on a stale file. This cannot
        // beat a reader holding an exclusive (no-share) lock -- if this also
        // fails, the fix must be on the DOM side (open with shared read/delete).
        BOOL copied = FALSE;
        DWORD copyError = ERROR_SUCCESS;
        if (!renamed)
        {
            copied = CopyFileA(mergePreviewTempPath,
                mergePreviewPath, FALSE);
            copyError = copied ? ERROR_SUCCESS : GetLastError();
        }
        const BOOL publishOk = renamed || copied;
        WIN32_FILE_ATTRIBUTE_DATA targetAttrs = {};
        const BOOL targetStatOk = GetFileAttributesExA(mergePreviewPath,
            GetFileExInfoStandard, &targetAttrs);
        const unsigned long long targetBytes = targetStatOk
            ? (static_cast<unsigned long long>(targetAttrs.nFileSizeHigh)
                << 32) | targetAttrs.nFileSizeLow
            : 0ULL;
        // Observability: emit a full WRITE record on change or every ~2s
        // (heartbeat) so a stuck feed still produces a visible line. Important:
        // BUILD_041 logged "ok" even when CopyFileA failed. BUILD_042 makes the
        // producer/consumer fault line explicit.
        static int64_t s_lastThroughMs = INT64_MIN;
        static int s_lastRawCount = -2;
        static int s_lastMergedCount = -2;
        static BOOL s_lastRenamed = -1;
        static BOOL s_lastCopied = -1;
        static BOOL s_lastPublishOk = -1;
        static DWORD s_lastRenameError = 0xFFFFFFFFul;
        static DWORD s_lastCopyError = 0xFFFFFFFFul;
        static int64_t s_lastWriteHeartbeatMs = INT64_MIN;
        const int64_t throughMs =
            sourceBars[first + through].DateTime.ToUNIXTimeInMilliseconds();
        const int64_t nowMs = ChrisDOMExternal::NowUnixMs();
        const bool writeChanged =
            throughMs != s_lastThroughMs ||
            rawCount != s_lastRawCount ||
            mergedCount != s_lastMergedCount ||
            renamed != s_lastRenamed ||
            copied != s_lastCopied ||
            publishOk != s_lastPublishOk ||
            renameError != s_lastRenameError ||
            copyError != s_lastCopyError;
        if (writeChanged || nowMs - s_lastWriteHeartbeatMs >= 2000)
        {
            s_lastThroughMs = throughMs;
            s_lastRawCount = rawCount;
            s_lastMergedCount = mergedCount;
            s_lastRenamed = renamed;
            s_lastCopied = copied;
            s_lastPublishOk = publishOk;
            s_lastRenameError = renameError;
            s_lastCopyError = copyError;
            s_lastWriteHeartbeatMs = nowMs;
            SCString dbg;
            dbg.Format(
                "SHOW-WRITE %s: through=%s startIdx=%d throughIdx=%d "
                "rawStart=%d rawCount=%d mergedSize=%d mergedStart=%d "
                "mergedCount=%d rawTailBars=%d keepRecentRaw=%d "
                "mergeRule=swing-truth-v6-same-dir-continuation boundary=%d "
                "rename=%s copy=%s renameErr=%lu copyErr=%lu "
                "targetStat=%s targetBytes=%llu -> merge_preview.txt",
                publishOk ? "ok" : "FAIL",
                nowText.GetChars(), start, through, rawStart, rawCount,
                static_cast<int>(mergedBars.size()), mergedStart, mergedCount,
                rawTailBars, showKeepRecentRawBars, boundaryIndex,
                renamed ? "ok" : "FAIL",
                renamed ? "n/a" : (copied ? "ok" : "FAIL"),
                static_cast<unsigned long>(renameError),
                static_cast<unsigned long>(copyError),
                targetStatOk ? "ok" : "FAIL", targetBytes);
            (void)dbg;
        }
    }

    static int WriteContextBarsToChart(SCStudyInterfaceRef sc,
        const std::vector<ContextBar>& sourceBars, const int maxOutputBars,
        const bool enableMergePrototype, const bool manualMergeSessionActive,
        const int mergeFocusIndex, const int mergeLookbackBars,
        const bool colorPauseBars, RuntimeState& state)
    {
        const int outputCount = MinInt(static_cast<int>(sourceBars.size()),
            MaxInt(1, maxOutputBars));

        const int first = static_cast<int>(sourceBars.size()) - outputCount;
        std::vector<ContextBar> displayBars;
        displayBars.reserve(static_cast<size_t>(outputCount));
        for (int out = 0; out < outputCount; ++out)
            displayBars.push_back(sourceBars[first + out]);

        int mergeStartIndex = -1;
        if (enableMergePrototype && manualMergeSessionActive)
        {
            int evaluatedDecision = 0;
            SCString evaluatedReason;
            const int evaluatedIndex = ApplyStepMergeDecision(displayBars,
                state.LastEvaluatedMergeSourceIndex, evaluatedReason,
                evaluatedDecision);
            state.LastEvaluatedMergeIndex = evaluatedIndex;
            state.LastEvaluatedMergeDecision = evaluatedDecision;
            state.LastEvaluatedMergeReason = evaluatedReason;
            mergeStartIndex = evaluatedIndex;
        }

        sc.ResizeArrays(static_cast<int>(displayBars.size()));

        for (int out = 0; out < static_cast<int>(displayBars.size()); ++out)
        {
            const ContextBar& bar = displayBars[out];
            sc.DateTimeOut[out] = bar.DateTime;
            sc.Subgraph[SC_OPEN][out] = bar.Open;
            sc.Subgraph[SC_HIGH][out] = bar.High;
            sc.Subgraph[SC_LOW][out] = bar.Low;
            sc.Subgraph[SC_LAST][out] = bar.Close;
            sc.Subgraph[SC_VOLUME][out] = bar.Volume;
            sc.Subgraph[SC_NUM_TRADES][out] = bar.NumTrades;
            sc.Subgraph[SC_OHLC_AVG][out] =
                (bar.Open + bar.High + bar.Low + bar.Close) * 0.25f;
            sc.Subgraph[SC_HLC_AVG][out] =
                (bar.High + bar.Low + bar.Close) / 3.0f;
            sc.Subgraph[SC_HL_AVG][out] = (bar.High + bar.Low) * 0.5f;
            sc.Subgraph[SC_BIDVOL][out] = bar.BidVolume;
            sc.Subgraph[SC_ASKVOL][out] = bar.AskVolume;
            sc.Subgraph[SG_SOURCE_BARS][out] =
                static_cast<float>(bar.SourceBars);
            sc.Subgraph[SG_FIRST_SOURCE_INDEX][out] =
                static_cast<float>(bar.FirstSourceIndex);
            sc.Subgraph[SG_LAST_SOURCE_INDEX][out] =
                static_cast<float>(bar.LastSourceIndex);
            sc.Subgraph[SG_PAUSE_BARS][out] =
                static_cast<float>(bar.PauseBars);
            sc.Subgraph[SG_MERGE_MARK][out] =
                static_cast<float>(bar.MergeMark);

            const bool visibleInsidePause =
                out > 0 && IsPauseRelativeToPrevious(displayBars[out - 1],
                    bar);
            COLORREF color = bar.Close >= bar.Open
                ? RGB(0, 220, 80)
                : RGB(235, 70, 70);
            if (bar.MergeMark != 0)
            {
                color = RGB(95, 105, 125);
            }
            else if (colorPauseBars &&
                (bar.PauseBars > 0 || visibleInsidePause))
            {
                color = RGB(185, 165, 65);
            }
            for (int subgraph = SC_OPEN; subgraph <= SC_LAST; ++subgraph)
                sc.Subgraph[subgraph].DataColor[out] = color;
        }

        return mergeStartIndex;
    }

    static int FindOutputIndexForSourceIndex(SCStudyInterfaceRef sc,
        const int sourceIndex)
    {
        if (sc.OutArraySize <= 0)
            return -1;
        if (sourceIndex < 0)
            return -1;

        int firstKnownSource = -1;
        int lastKnownSource = -1;
        for (int index = 0; index < sc.OutArraySize; ++index)
        {
            const int firstSource = static_cast<int>(
                sc.Subgraph[SG_FIRST_SOURCE_INDEX][index]);
            const int lastSource = static_cast<int>(
                sc.Subgraph[SG_LAST_SOURCE_INDEX][index]);
            if (firstSource < 0 || lastSource < 0)
                continue;
            if (firstKnownSource < 0)
                firstKnownSource = firstSource;
            lastKnownSource = lastSource;
        }

        if (firstKnownSource >= 0 &&
            (sourceIndex < firstKnownSource || sourceIndex > lastKnownSource))
        {
            if (sourceIndex >= 0 && sourceIndex < sc.OutArraySize)
                return sourceIndex;
            return sourceIndex < firstKnownSource ? 0 : sc.OutArraySize - 1;
        }

        int bestIndex = 0;
        for (int index = 0; index < sc.OutArraySize; ++index)
        {
            const int firstSource = static_cast<int>(
                sc.Subgraph[SG_FIRST_SOURCE_INDEX][index]);
            const int lastSource = static_cast<int>(
                sc.Subgraph[SG_LAST_SOURCE_INDEX][index]);
            if (firstSource < 0 || lastSource < 0)
                continue;

            if (sourceIndex >= firstSource && sourceIndex <= lastSource)
                return index;
            if (lastSource <= sourceIndex)
                bestIndex = index;
            else if (sourceIndex < firstSource)
                return bestIndex;
        }

        return ClampInt(bestIndex, 0, sc.OutArraySize - 1);
    }

    static void EnsureTrainingLogDirectory();
    static void WriteJsonString(FILE* file, const char* value);
    static const char* RelationToPrevious(SCStudyInterfaceRef sc,
        const int index);
    static const char* MergeHintFromRelation(const char* relation);

    static void WriteOutputBarContext(FILE* file, SCStudyInterfaceRef sc,
        const char* prefix, const int index)
    {
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_index\":", file);
        fprintf(file, "%d", index);

        if (index < 0 || index >= sc.OutArraySize)
            return;

        const int64_t barMs =
            sc.DateTimeOut[index].ToUNIXTimeInMilliseconds();
        const SCString barTime = sc.FormatDateTimeMS(sc.DateTimeOut[index]);
        const int firstSourceIndex = static_cast<int>(
            sc.Subgraph[SG_FIRST_SOURCE_INDEX][index]);
        const int lastSourceIndex = static_cast<int>(
            sc.Subgraph[SG_LAST_SOURCE_INDEX][index]);
        const int pauseBars = static_cast<int>(
            sc.Subgraph[SG_PAUSE_BARS][index]);
        const int mergeMark = static_cast<int>(
            sc.Subgraph[SG_MERGE_MARK][index]);
        const char* relation = RelationToPrevious(sc, index);
        const char* mergeHint = MergeHintFromRelation(relation);

        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_bar_ms\":", file);
        fprintf(file, "%lld", static_cast<long long>(barMs));
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_bar_time\":", file);
        WriteJsonString(file, barTime.GetChars());
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_open\":", file);
        fprintf(file, "%.8f", sc.Subgraph[SC_OPEN][index]);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_high\":", file);
        fprintf(file, "%.8f", sc.Subgraph[SC_HIGH][index]);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_low\":", file);
        fprintf(file, "%.8f", sc.Subgraph[SC_LOW][index]);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_close\":", file);
        fprintf(file, "%.8f", sc.Subgraph[SC_LAST][index]);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_source_first\":", file);
        fprintf(file, "%d", firstSourceIndex);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_source_last\":", file);
        fprintf(file, "%d", lastSourceIndex);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_pause_bars\":", file);
        fprintf(file, "%d", pauseBars);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_merge_mark\":", file);
        fprintf(file, "%d", mergeMark);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_relation_to_previous\":", file);
        WriteJsonString(file, relation);
        fputs(",\"", file);
        fputs(prefix, file);
        fputs("_merge_hint\":", file);
        WriteJsonString(file, mergeHint);
    }

    static void DrawStatusLabel(SCStudyInterfaceRef sc, const int seconds,
        const int outputBars, const int sourceBars,
        const bool mergePrototypeEnabled,
        const bool manualMergeSessionActive,
        const bool autoReviewActive)
    {
        if (outputBars <= 0)
            return;

        float high = sc.Subgraph[SC_HIGH][outputBars - 1];
        if (high == 0.0f)
            high = sc.Subgraph[SC_LAST][outputBars - 1];

        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_TEXT;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_STATUS_LABEL;
        tool.BeginIndex = outputBars - 1;
        tool.BeginValue = high + static_cast<float>(sc.TickSize * 4.0);
        tool.Color = RGB(0, 255, 255);
        tool.FontSize = 9;
        tool.FontBold = 1;
        tool.Text.Format("TestDOM %ds  %d bars  src %d  %s%s%s",
            seconds, outputBars, sourceBars, BUILD,
            mergePrototypeEnabled ? "  MERGE TEST" : "",
            autoReviewActive ? "  AUTO 14:30" :
            (manualMergeSessionActive ? "  ACTIVE" : "  WAIT #81"));
        sc.UseTool(tool);
    }

    static void DrawMergeStartLine(SCStudyInterfaceRef sc,
        const int mergeStartIndex)
    {
        if (mergeStartIndex < 0 || mergeStartIndex >= sc.OutArraySize)
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_MERGE_START);
            return;
        }

        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_VERTICALLINE;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_MERGE_START;
        tool.BeginIndex = mergeStartIndex;
        tool.Color = RGB(255, 215, 0);
        tool.LineWidth = 2;
        tool.Text = "5 RAW BARS";
        sc.UseTool(tool);
    }

    static void DrawMergeReasonLabel(SCStudyInterfaceRef sc,
        const RuntimeState& state)
    {
        if (state.LastEvaluatedMergeIndex < 0 ||
            state.LastEvaluatedMergeIndex >= sc.OutArraySize ||
            state.LastEvaluatedMergeReason.IsEmpty())
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_MERGE_REASON);
            return;
        }

        float value = sc.Subgraph[SC_HIGH][state.LastEvaluatedMergeIndex];
        if (value == 0.0f)
            value = sc.Subgraph[SC_LAST][state.LastEvaluatedMergeIndex];

        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_TEXT;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_MERGE_REASON;
        tool.BeginIndex = state.LastEvaluatedMergeIndex;
        tool.BeginValue = value + static_cast<float>(sc.TickSize * 6.0);
        tool.Color = state.LastEvaluatedMergeDecision != 0
            ? RGB(180, 190, 205)
            : RGB(255, 215, 0);
        tool.FontSize = 9;
        tool.FontBold = 1;
        tool.Text = state.LastEvaluatedMergeReason;
        sc.UseTool(tool);
    }

    static void DrawAutoReviewFocusLine(SCStudyInterfaceRef sc,
        const RuntimeState& state)
    {
        if (!state.AutoReviewActive || state.LastEvaluatedMergeIndex < 0 ||
            state.LastEvaluatedMergeIndex >= sc.OutArraySize)
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_AUTO_REVIEW_FOCUS);
            return;
        }

        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_VERTICALLINE;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_AUTO_REVIEW_FOCUS;
        tool.BeginIndex = state.LastEvaluatedMergeIndex;
        tool.Color = RGB(0, 255, 255);
        tool.LineWidth = 3;
        tool.Text = "AUTO REVIEW";
        sc.UseTool(tool);
    }

    static void DrawShowLookbackLine(SCStudyInterfaceRef sc,
        const int lookbackStartIndex, const int lookbackEndIndex,
        const int barCount, const int barSeconds)
    {
        if (barCount <= 0 || lookbackStartIndex < 0 ||
            lookbackStartIndex >= sc.OutArraySize ||
            lookbackEndIndex < 0 || lookbackEndIndex >= sc.OutArraySize)
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_SHOW_LOOKBACK_START);
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_SHOW_LOOKBACK_END);
            return;
        }

        const SCDateTime halfBar =
            SCDateTime::SECONDS_Fraction(MaxInt(1, barSeconds) * 0.5);
        const SCDateTime startEdge =
            sc.DateTimeOut[lookbackStartIndex] - halfBar;
        const SCDateTime endEdge =
            sc.DateTimeOut[lookbackEndIndex] + halfBar;

        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_VERTICALLINE;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_SHOW_LOOKBACK_START;
        tool.BeginDateTime = startEdge;
        tool.Color = RGB(255, 128, 0);
        tool.LineWidth = 2;
        tool.Text.Format("DOM START %d RAW", barCount);
        sc.UseTool(tool);

        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_VERTICALLINE;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.LineNumber = LINE_SHOW_LOOKBACK_END;
        tool.BeginDateTime = endEdge;
        tool.Color = RGB(0, 255, 255);
        tool.LineWidth = 2;
        tool.Text.Format("DOM END %d RAW", barCount);
        sc.UseTool(tool);
    }

    static void DeleteLearnLabels(SCStudyInterfaceRef sc)
    {
        for (int index = 0; index < MAX_LEARN_LABELS; ++index)
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
                LINE_LEARN_LABEL_BASE + index);
        }
    }

    static void DrawLearnLabels(SCStudyInterfaceRef sc,
        const int anchorIndex, const int labelCount)
    {
        if (anchorIndex < 0 || anchorIndex >= sc.OutArraySize)
        {
            DeleteLearnLabels(sc);
            return;
        }

        const int clampedCount = ClampInt(labelCount, 1, MAX_LEARN_LABELS);
        for (int offset = 0; offset < MAX_LEARN_LABELS; ++offset)
        {
            const int barIndex = anchorIndex - offset;
            if (offset >= clampedCount || barIndex < 0)
            {
                sc.DeleteACSChartDrawing(sc.ChartNumber,
                    TOOL_DELETE_CHARTDRAWING, LINE_LEARN_LABEL_BASE + offset);
                continue;
            }

            float value = sc.Subgraph[SC_HIGH][barIndex];
            if (value == 0.0f)
                value = sc.Subgraph[SC_LAST][barIndex];

            s_UseTool tool;
            tool.Clear();
            tool.ChartNumber = sc.ChartNumber;
            tool.DrawingType = DRAWING_TEXT;
            tool.AddMethod = UTAM_ADD_OR_ADJUST;
            tool.LineNumber = LINE_LEARN_LABEL_BASE + offset;
            tool.BeginIndex = barIndex;
            tool.BeginValue = value + static_cast<float>(sc.TickSize *
                (offset == 0 ? 10.0 : 6.0));
            tool.Color = offset == 0 ? RGB(0, 255, 255) : RGB(245, 245, 245);
            tool.FontSize = offset == 0 ? 12 : 10;
            tool.FontBold = 1;
            tool.Text.Format("%d", offset);
            sc.UseTool(tool);
        }
    }

    static void EnsureTrainingLogDirectory()
    {
        CreateDirectoryA("D:\\Sierra\\SierraChart\\ACS_Source\\logs", nullptr);
        CreateDirectoryA(TRAINING_LOG_DIR, nullptr);
    }

    static void WriteJsonString(FILE* file, const char* value)
    {
        if (file == nullptr)
            return;

        fputc('"', file);
        if (value != nullptr)
        {
            for (const unsigned char* p =
                     reinterpret_cast<const unsigned char*>(value);
                 *p != 0; ++p)
            {
                switch (*p)
                {
                case '\\':
                    fputs("\\\\", file);
                    break;
                case '"':
                    fputs("\\\"", file);
                    break;
                case '\n':
                    fputs("\\n", file);
                    break;
                case '\r':
                    fputs("\\r", file);
                    break;
                case '\t':
                    fputs("\\t", file);
                    break;
                default:
                    if (*p < 0x20)
                        fprintf(file, "\\u%04x", static_cast<unsigned>(*p));
                    else
                        fputc(static_cast<int>(*p), file);
                    break;
                }
            }
        }
        fputc('"', file);
    }

    static const char* RelationToPrevious(SCStudyInterfaceRef sc,
        const int index)
    {
        if (index <= 0)
            return "first";

        const float high = sc.Subgraph[SC_HIGH][index];
        const float low = sc.Subgraph[SC_LOW][index];
        const float previousHigh = sc.Subgraph[SC_HIGH][index - 1];
        const float previousLow = sc.Subgraph[SC_LOW][index - 1];

        const bool madeHigherHigh = high > previousHigh;
        const bool madeLowerLow = low < previousLow;
        if (high <= previousHigh && low >= previousLow)
            return "inside";
        if (madeHigherHigh && madeLowerLow)
            return "outside";
        if (madeHigherHigh)
            return "higher_high";
        if (madeLowerLow)
            return "lower_low";
        return "overlap";
    }

    static const char* MergeHintFromRelation(const char* relation)
    {
        if (relation == nullptr)
            return "unknown";
        if (std::strcmp(relation, "inside") == 0)
            return "inside_absorb_candidate";
        if (std::strcmp(relation, "higher_high") == 0 ||
            std::strcmp(relation, "lower_low") == 0 ||
            std::strcmp(relation, "outside") == 0)
        {
            return "extreme_merge_candidate";
        }
        if (std::strcmp(relation, "first") == 0)
            return "first_context_bar";
        return "review_context_candidate";
    }

    static void WriteVisibleRightEdgeEvent(FILE* file, SCStudyInterfaceRef sc,
        const int seconds, const int firstRaw, const int lastRaw,
        const int first, const int last, const int activeRaw,
        const int activeIndex, const RuntimeState& state,
        const char* eventType)
    {
        if (file == nullptr || sc.OutArraySize <= 0 || last < 0 ||
            last >= sc.OutArraySize)
        {
            return;
        }

        const float open = sc.Subgraph[SC_OPEN][last];
        const float high = sc.Subgraph[SC_HIGH][last];
        const float low = sc.Subgraph[SC_LOW][last];
        const float close = sc.Subgraph[SC_LAST][last];
        const float volume = sc.Subgraph[SC_VOLUME][last];
        const float trades = sc.Subgraph[SC_NUM_TRADES][last];
        const float bidVolume = sc.Subgraph[SC_BIDVOL][last];
        const float askVolume = sc.Subgraph[SC_ASKVOL][last];
        const int sourceBars = static_cast<int>(
            sc.Subgraph[SG_SOURCE_BARS][last]);
        const int firstSourceIndex = static_cast<int>(
            sc.Subgraph[SG_FIRST_SOURCE_INDEX][last]);
        const int lastSourceIndex = static_cast<int>(
            sc.Subgraph[SG_LAST_SOURCE_INDEX][last]);
        const int pauseBars = static_cast<int>(
            sc.Subgraph[SG_PAUSE_BARS][last]);
        const int mergeMark = static_cast<int>(
            sc.Subgraph[SG_MERGE_MARK][last]);
        const int64_t barMs =
            sc.DateTimeOut[last].ToUNIXTimeInMilliseconds();
        const SCString barTime = sc.FormatDateTimeMS(sc.DateTimeOut[last]);
        const char* relation = RelationToPrevious(sc, last);
        const char* mergeHint = MergeHintFromRelation(relation);

        fputs("{\"type\":", file);
        WriteJsonString(file, eventType);
        fputs(",\"pc_ms\":", file);
        fprintf(file, "%lld", static_cast<long long>(NowUnixMs()));
        fputs(",\"study\":\"ChrisStudies_TestDOM_Chart\"", file);
        fputs(",\"build\":", file);
        WriteJsonString(file, BUILD);
        fputs(",\"chart\":", file);
        fprintf(file, "%d", sc.ChartNumber);
        fputs(",\"symbol\":", file);
        WriteJsonString(file, sc.Symbol.GetChars());
        fputs(",\"bar_seconds\":", file);
        fprintf(file, "%d", seconds);
        fputs(",\"visible_first_raw\":", file);
        fprintf(file, "%d", firstRaw);
        fputs(",\"visible_last_raw\":", file);
        fprintf(file, "%d", lastRaw);
        fputs(",\"visible_first\":", file);
        fprintf(file, "%d", first);
        fputs(",\"visible_last\":", file);
        fprintf(file, "%d", last);
        fputs(",\"right_index\":", file);
        fprintf(file, "%d", last);
        fputs(",\"out_bars\":", file);
        fprintf(file, "%d", sc.OutArraySize);
        fputs(",\"is_last_output_bar\":", file);
        fputs(last == sc.OutArraySize - 1 ? "true" : "false", file);
        fputs(",\"right_bar_ms\":", file);
        fprintf(file, "%lld", static_cast<long long>(barMs));
        fputs(",\"right_bar_time\":", file);
        WriteJsonString(file, barTime.GetChars());
        fputs(",\"open\":", file);
        fprintf(file, "%.8f", open);
        fputs(",\"high\":", file);
        fprintf(file, "%.8f", high);
        fputs(",\"low\":", file);
        fprintf(file, "%.8f", low);
        fputs(",\"close\":", file);
        fprintf(file, "%.8f", close);
        fputs(",\"volume\":", file);
        fprintf(file, "%.2f", volume);
        fputs(",\"trades\":", file);
        fprintf(file, "%.2f", trades);
        fputs(",\"bid_volume\":", file);
        fprintf(file, "%.2f", bidVolume);
        fputs(",\"ask_volume\":", file);
        fprintf(file, "%.2f", askVolume);
        fputs(",\"source_bars\":", file);
        fprintf(file, "%d", sourceBars);
        fputs(",\"manual_merge_active\":", file);
        fputs(state.ManualMergeSessionActive ? "true" : "false", file);
        fputs(",\"manual_merge_anchor_source\":", file);
        fprintf(file, "%d", state.ManualMergeAnchorSourceIndex);
        fputs(",\"manual_merge_focus_source\":", file);
        fprintf(file, "%d", state.ManualMergeFocusSourceIndex);
        fputs(",\"auto_review_active\":", file);
        fputs(state.AutoReviewActive ? "true" : "false", file);
        fputs(",\"auto_review_index\":", file);
        fprintf(file, "%d", state.AutoReviewIndex);
        fputs(",\"merge_focus_index\":", file);
        fprintf(file, "%d", state.LastMergeFocusIndex);
        fputs(",\"merge_line_index\":", file);
        fprintf(file, "%d", state.LastMergeLineIndex);
        fputs(",\"merge_line_distance\":", file);
        fprintf(file, "%d",
            state.LastMergeFocusIndex >= 0 && state.LastMergeLineIndex >= 0
            ? state.LastMergeFocusIndex - state.LastMergeLineIndex
            : -1);
        fputs(",\"last_evaluated_merge_source\":", file);
        fprintf(file, "%d", state.LastEvaluatedMergeSourceIndex);
        fputs(",\"last_evaluated_merge_index\":", file);
        fprintf(file, "%d", state.LastEvaluatedMergeIndex);
        fputs(",\"last_evaluated_merge_decision\":", file);
        fprintf(file, "%d", state.LastEvaluatedMergeDecision);
        fputs(",\"last_evaluated_merge_reason\":", file);
        WriteJsonString(file, state.LastEvaluatedMergeReason.GetChars());
        fputs(",\"right_source_first\":", file);
        fprintf(file, "%d", firstSourceIndex);
        fputs(",\"right_source_last\":", file);
        fprintf(file, "%d", lastSourceIndex);
        fputs(",\"pause_bars\":", file);
        fprintf(file, "%d", pauseBars);
        fputs(",\"merge_mark\":", file);
        fprintf(file, "%d", mergeMark);
        fputs(",\"active_tool_index_raw\":", file);
        fprintf(file, "%d", activeRaw);
        WriteOutputBarContext(file, sc, "active", activeIndex);
        const int focusIndex =
            (activeIndex >= 0 && activeIndex < sc.OutArraySize)
            ? activeIndex
            : last;
        fputs(",\"focus_kind\":", file);
        WriteJsonString(file,
            focusIndex == activeIndex ? "active_tool" : "visible_right");
        WriteOutputBarContext(file, sc, "focus", focusIndex);
        fputs(",\"relation_to_previous\":", file);
        WriteJsonString(file, relation);
        fputs(",\"merge_hint\":", file);
        WriteJsonString(file, mergeHint);
        fputs("}\n", file);
        fflush(file);
    }

    static void AppendVisibleRightEdgeEvent(SCStudyInterfaceRef sc,
        RuntimeState& state, const int seconds, const char* eventType)
    {
        if (sc.OutArraySize <= 0)
            return;

        EnsureTrainingLogDirectory();

        const int firstRaw = sc.IndexOfFirstVisibleBar;
        const int lastRaw = sc.IndexOfLastVisibleBar;
        const int first = FindOutputIndexForSourceIndex(sc, firstRaw);
        const int last = FindOutputIndexForSourceIndex(sc, lastRaw);
        const int activeRaw = static_cast<int>(sc.ActiveToolIndex);
        const int activeIndex = FindOutputIndexForSourceIndex(sc, activeRaw);

        FILE* appendFile = nullptr;
        if (fopen_s(&appendFile, TRAINING_SESSION_LOG_PATH, "ab") == 0 &&
            appendFile != nullptr)
        {
            WriteVisibleRightEdgeEvent(appendFile, sc, seconds, firstRaw,
                lastRaw, first, last, activeRaw, activeIndex, state,
                eventType);
            fclose(appendFile);
        }

        FILE* currentFile = nullptr;
        if (fopen_s(&currentFile, TRAINING_CURRENT_PATH, "wb") == 0 &&
            currentFile != nullptr)
        {
            WriteVisibleRightEdgeEvent(currentFile, sc, seconds, firstRaw,
                lastRaw, first, last, activeRaw, activeIndex, state,
                eventType);
            fclose(currentFile);
        }

        state.LastLoggedVisibleFirstRaw = firstRaw;
        state.LastLoggedVisibleLastRaw = lastRaw;
        state.LastLoggedRightIndex = last;
        state.LastLoggedOutputBars = sc.OutArraySize;
        state.LastLoggedSeconds = seconds;
        state.LastLoggedRightBarMs =
            sc.DateTimeOut[last].ToUNIXTimeInMilliseconds();
        state.LastLoggedOpen = sc.Subgraph[SC_OPEN][last];
        state.LastLoggedHigh = sc.Subgraph[SC_HIGH][last];
        state.LastLoggedLow = sc.Subgraph[SC_LOW][last];
        state.LastLoggedClose = sc.Subgraph[SC_LAST][last];
    }

    static void MaybeLogVisibleRightEdge(SCStudyInterfaceRef sc,
        RuntimeState& state, const int seconds,
        const bool logFormingBarUpdates)
    {
        if (sc.OutArraySize <= 0)
            return;

        const int firstRaw = sc.IndexOfFirstVisibleBar;
        const int lastRaw = sc.IndexOfLastVisibleBar;
        const int last = FindOutputIndexForSourceIndex(sc, lastRaw);
        if (last < 0)
            return;
        const int64_t rightBarMs =
            sc.DateTimeOut[last].ToUNIXTimeInMilliseconds();
        const float open = sc.Subgraph[SC_OPEN][last];
        const float high = sc.Subgraph[SC_HIGH][last];
        const float low = sc.Subgraph[SC_LOW][last];
        const float close = sc.Subgraph[SC_LAST][last];

        const bool viewChanged =
            firstRaw != state.LastLoggedVisibleFirstRaw ||
            lastRaw != state.LastLoggedVisibleLastRaw ||
            last != state.LastLoggedRightIndex ||
            sc.OutArraySize != state.LastLoggedOutputBars ||
            seconds != state.LastLoggedSeconds ||
            rightBarMs != state.LastLoggedRightBarMs;
        const bool priceChanged =
            open != state.LastLoggedOpen ||
            high != state.LastLoggedHigh ||
            low != state.LastLoggedLow ||
            close != state.LastLoggedClose;

        if (!state.TrainingSessionStarted)
        {
            AppendVisibleRightEdgeEvent(sc, state, seconds,
                "TESTDOM_TRAINING_SESSION_START");
            state.TrainingSessionStarted = true;
            return;
        }

        if (viewChanged)
        {
            AppendVisibleRightEdgeEvent(sc, state, seconds,
                "TESTDOM_VISIBLE_RIGHT_EDGE");
        }
        else if (logFormingBarUpdates && priceChanged)
        {
            AppendVisibleRightEdgeEvent(sc, state, seconds,
                "TESTDOM_RIGHT_EDGE_PRICE_UPDATE");
        }
    }

    static void DeleteOwnedDrawings(SCStudyInterfaceRef sc)
    {
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_STATUS_LABEL);
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_MERGE_START);
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_MERGE_REASON);
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_AUTO_REVIEW_FOCUS);
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_SHOW_LOOKBACK_START);
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            LINE_SHOW_LOOKBACK_END);
        DeleteLearnLabels(sc);
    }
}

SCSFExport scsf_ChrisStudies_DOM_external_LiveMerge(SCStudyInterfaceRef sc)
{
    using namespace ChrisDOMExternal;

    if (sc.SetDefaults)
    {
        SCString graphName;
        graphName.Format("01_DOM_LIVE (%s)", BUILD);
        sc.GraphName = graphName;
        sc.StudyDescription =
            "LIVE-only DOM candle data feed. Aggregates the host chart into "
            "3-second context bars, publishes the current forming bar and "
            "merged history to the external DOM. This does not publish DOM "
            "book liquidity or recent bid/ask tape. No inputs or logs.";
        sc.GraphRegion = 0;
        sc.AutoLoop = 0;
        sc.IsCustomChart = 1;
        sc.GraphDrawType = GDT_CANDLESTICK;
        sc.StandardChartHeader = 1;
        sc.DrawZeros = 0;
        sc.GraphUsesChartColors = 0;
        sc.MaintainAdditionalChartDataArrays = 1;
        sc.MaintainVolumeAtPriceData = 1;
        sc.UpdateAlways = 1;

        sc.Subgraph[SC_OPEN].Name = "Open";
        sc.Subgraph[SC_OPEN].DrawStyle = DRAWSTYLE_LINE;
        sc.Subgraph[SC_HIGH].Name = "High";
        sc.Subgraph[SC_HIGH].DrawStyle = DRAWSTYLE_LINE;
        sc.Subgraph[SC_LOW].Name = "Low";
        sc.Subgraph[SC_LOW].DrawStyle = DRAWSTYLE_LINE;
        sc.Subgraph[SC_LAST].Name = "Close";
        sc.Subgraph[SC_LAST].DrawStyle = DRAWSTYLE_LINE;
        sc.Subgraph[SC_VOLUME].Name = "Volume";
        sc.Subgraph[SC_VOLUME].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_NUM_TRADES].Name = "Number of Trades";
        sc.Subgraph[SC_NUM_TRADES].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_OHLC_AVG].Name = "OHLC Avg";
        sc.Subgraph[SC_OHLC_AVG].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_HLC_AVG].Name = "HLC Avg";
        sc.Subgraph[SC_HLC_AVG].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_HL_AVG].Name = "HL Avg";
        sc.Subgraph[SC_HL_AVG].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_BIDVOL].Name = "Bid Volume";
        sc.Subgraph[SC_BIDVOL].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SC_ASKVOL].Name = "Ask Volume";
        sc.Subgraph[SC_ASKVOL].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SG_SOURCE_BARS].Name = "Source Bars";
        sc.Subgraph[SG_SOURCE_BARS].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SG_FIRST_SOURCE_INDEX].Name = "First Source Index";
        sc.Subgraph[SG_FIRST_SOURCE_INDEX].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SG_LAST_SOURCE_INDEX].Name = "Last Source Index";
        sc.Subgraph[SG_LAST_SOURCE_INDEX].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SG_PAUSE_BARS].Name = "Pause Bars";
        sc.Subgraph[SG_PAUSE_BARS].DrawStyle = DRAWSTYLE_IGNORE;
        sc.Subgraph[SG_MERGE_MARK].Name = "Merge Mark";
        sc.Subgraph[SG_MERGE_MARK].DrawStyle = DRAWSTYLE_IGNORE;

        for (int inputIndex = 0; inputIndex < 64; ++inputIndex)
            sc.Input[inputIndex].Name = "";

        return;
    }

    if (sc.LastCallToFunction)
    {
        DeleteOwnedDrawings(sc);
        CloseState(sc);
        return;
    }

    RuntimeState* state = GetState(sc);
    const int effectiveSeconds = 3;
    state->LastEffectiveSeconds = effectiveSeconds;

    std::vector<ContextBar> builtBars;
    builtBars.reserve(static_cast<size_t>(
        MaxInt(1, 20000 / effectiveSeconds + 4)));
    BuildContextBars(sc, effectiveSeconds, 50000, builtBars);

    const int requestedOutputBars = LIVE_RAW_HISTORY_BARS;
    const int outputCount = OutputCountForSourceBars(builtBars,
        requestedOutputBars);
    const int mode = 2;
    const int requestedTimeHHMM = 0;
    const int requestedThroughHHMM = 0;
    const int requestedShowBarsFromStart = LIVE_RAW_HISTORY_BARS;
    const int requestedShowKeepRecentRawBars = 0;
    const int requestedShowThroughOffsetBars = 0;
    const int requestedShowDriverMode = 0;
    const bool learnModeEnabled = false;
    const bool showModeEnabled = false;
    const bool liveModeEnabled = true;
    const bool publishModeEnabled = true;
    const int previewReferenceDate = ResolvePreviewReferenceDate(sc, builtBars,
        requestedOutputBars);
    int learnAnchorIndex = -1;

    if (learnModeEnabled)
    {
        state->AutoReviewActive = false;
        learnAnchorIndex = FindReviewStartIndexOnDate(sc, builtBars,
            requestedOutputBars, requestedTimeHHMM, previewReferenceDate);
        state->LastLearnAnchorIndex = learnAnchorIndex;
        state->ManualMergeSessionActive = true;
        state->ManualMergeAnchorSourceIndex =
            SourceIndexForOutputIndex(builtBars, requestedOutputBars,
                learnAnchorIndex);
        state->ManualMergeFocusSourceIndex =
            state->ManualMergeAnchorSourceIndex;
        state->LastEvaluatedMergeSourceIndex = -1;
        state->LastEvaluatedMergeIndex = -1;
        state->LastEvaluatedMergeReason.Clear();
    }

    if (publishModeEnabled)
        state->AutoReviewActive = false;

    if (publishModeEnabled && outputCount > 0)
    {
        state->ManualMergeSessionActive = true;
        state->ManualMergeFocusSourceIndex =
            SourceIndexForOutputIndex(builtBars, requestedOutputBars,
                outputCount - 1);
        state->LastEvaluatedMergeSourceIndex =
            state->ManualMergeFocusSourceIndex;
    }
    else if (outputCount <= 0)
    {
        state->AutoReviewActive = false;
    }

    const bool showControlChanged =
        state->LastMode != mode ||
        state->LastRequestedHHMM != requestedTimeHHMM ||
        state->LastRequestedThroughHHMM != requestedThroughHHMM ||
        state->LastRequestedShowBarsFromStart != requestedShowBarsFromStart ||
        state->LastRequestedShowKeepRecentRawBars !=
            requestedShowKeepRecentRawBars ||
        state->LastRequestedShowDriverMode != requestedShowDriverMode ||
        state->LastRequestedShowThroughOffsetBars !=
            requestedShowThroughOffsetBars;
    const int showStartIndex = showModeEnabled
        ? FindReviewStartIndexOnDate(sc, builtBars, requestedOutputBars,
            requestedTimeHHMM, previewReferenceDate)
        : -1;
    // SHOW values 1+ are a lookback window ending at the chart's right edge.
    // ActiveToolIndex is diagnostic only here; mouse hover must not move it.
    int showPreviewThroughIndex = -1;
    const int activeRawIndex = static_cast<int>(sc.ActiveToolIndex);
    const int activeOutputIndex = publishModeEnabled
        ? ResolveOutputIndexFromChartIndex(builtBars, requestedOutputBars,
            activeRawIndex)
        : -1;
    const int activeOutputDate = DateForOutputIndex(builtBars,
        requestedOutputBars, activeOutputIndex);
    const int visibleFirstRawIndex = static_cast<int>(sc.IndexOfFirstVisibleBar);
    const int visibleFirstOutputIndex = publishModeEnabled
        ? ResolveOutputIndexFromChartIndex(builtBars, requestedOutputBars,
            visibleFirstRawIndex)
        : -1;
    const int visibleFirstOutputDate = DateForOutputIndex(builtBars,
        requestedOutputBars, visibleFirstOutputIndex);
    const int visibleRawIndex = static_cast<int>(sc.IndexOfLastVisibleBar);
    const int visibleOutputIndex = publishModeEnabled
        ? ResolveOutputIndexFromChartIndex(builtBars, requestedOutputBars,
            visibleRawIndex)
        : -1;
    const int visibleOutputDate = DateForOutputIndex(builtBars,
        requestedOutputBars, visibleOutputIndex);
    int pixelLeft = -1;
    int pixelRight = -1;
    int pixelRightX = -1;
    int pixelActiveX = -1;
    int pixelLastOutputX = -1;
    int pixelScanHits = 0;
    int pixelRightOutputIndex = showModeEnabled
        ? ResolveRightVisibleOutputIndexFromPixels(sc, builtBars,
            requestedOutputBars, activeOutputIndex, pixelLeft, pixelRight,
            pixelRightX, pixelActiveX, pixelLastOutputX, pixelScanHits)
        : -1;
    int pixelRightOutputDate = DateForOutputIndex(builtBars,
        requestedOutputBars, pixelRightOutputIndex);
    const bool replayAvailable = publishModeEnabled && sc.IsReplayRunning() &&
        !sc.CurrentDateTimeForReplay.IsUnset();
    const int replayOutputIndex = replayAvailable
        ? FindOutputIndexAtOrBeforeDateTime(builtBars, requestedOutputBars,
            sc.CurrentDateTimeForReplay, previewReferenceDate)
        : -1;
    const int replayOutputDate = DateForOutputIndex(builtBars,
        requestedOutputBars, replayOutputIndex);
    const int replayHHMM = replayAvailable
        ? DateTimeToHHMM(sc, sc.CurrentDateTimeForReplay)
        : -1;
    const int pointerEventType = static_cast<int>(sc.PointerEventType);
    const bool pointerClickCanDriveActive =
        pointerEventType == SC_POINTER_BUTTON_DOWN ||
        pointerEventType == SC_POINTER_BUTTON_UP;
    bool usedReplayThrough = false;
    bool usedVisibleThrough = false;
    bool usedActiveThrough = false;
    bool usedRelativeActiveThrough = false;
    bool usedManualStep = false;
    bool heldPreviousThrough = false;
    const char* showThroughSource = "none";
    const int manualShowBarCount = MaxInt(1, requestedShowBarsFromStart);
    int effectiveShowBarCount = manualShowBarCount;
    const int activeStepWindowBars = 2000;
    const int activePreStartWindowBars = 120;
    int showLookbackStartIndex = -1;
    const bool activeOutputIsUsable =
        activeOutputIndex >= 0 &&
        activeOutputIndex < outputCount &&
        activeOutputDate == previewReferenceDate;
    const bool visibleOutputIsUsable =
        visibleOutputIndex >= 0 &&
        visibleOutputIndex < outputCount &&
        visibleOutputDate == previewReferenceDate;
    const bool pixelRightOutputIsUsable =
        pixelRightOutputIndex >= 0 &&
        pixelRightOutputIndex < outputCount;
    const bool replayOutputIsUsable =
        replayOutputIndex >= 0 &&
        replayOutputIndex < outputCount &&
        replayOutputDate == previewReferenceDate;
    const bool lookbackModeEnabled =
        requestedThroughHHMM <= 0 &&
        requestedShowBarsFromStart > 0 &&
        showStartIndex >= 0;
    if (!showModeEnabled || requestedShowBarsFromStart <= 0)
    {
        state->ShowLookbackAnchorOutputIndex = -1;
        state->ShowLookbackBaseVisibleOutputIndex = -1;
        state->ShowLookbackBaseActiveOutputIndex = -1;
        state->ShowLookbackNeedsBaseCapture = 0;
        state->ShowControlledThroughOutputIndex = -1;
    }
    else if (showControlChanged ||
        state->ShowLookbackAnchorOutputIndex < 0 ||
        state->ShowLookbackAnchorOutputIndex >= outputCount)
    {
        state->ShowLookbackAnchorOutputIndex = showStartIndex >= 0
            ? showStartIndex
            : MaxInt(0, outputCount - 1);
        state->ShowLookbackBaseVisibleOutputIndex = -1;
        state->ShowLookbackBaseActiveOutputIndex = -1;
        state->ShowLookbackNeedsBaseCapture = 1;
        state->ShowControlledThroughOutputIndex = -1;
    }
    if (showModeEnabled && requestedShowBarsFromStart > 0 &&
        !showControlChanged &&
        state->ShowLookbackNeedsBaseCapture != 0)
    {
        if (visibleOutputIsUsable)
        {
            state->ShowLookbackBaseVisibleOutputIndex = visibleOutputIndex;
            state->ShowLookbackNeedsBaseCapture = 0;
        }
        if (activeOutputIsUsable)
            state->ShowLookbackBaseActiveOutputIndex = activeOutputIndex;
    }
    const bool activeCanDriveStep =
        requestedThroughHHMM <= 0 &&
        requestedShowBarsFromStart == 0 &&
        showStartIndex >= 0 &&
        activeOutputIndex >= showStartIndex &&
        activeOutputIndex < outputCount &&
        activeOutputIndex <= showStartIndex + activeStepWindowBars - 1 &&
        activeOutputDate == previewReferenceDate;
    const bool activeCanDriveRelativeStep =
        requestedThroughHHMM <= 0 &&
        requestedShowBarsFromStart == 0 &&
        showStartIndex >= 0 &&
        activeOutputIndex >= showStartIndex - activePreStartWindowBars &&
        activeOutputIndex < showStartIndex &&
        activeOutputDate == previewReferenceDate;
    if (showControlChanged || !activeCanDriveRelativeStep)
        state->ShowStepBaseActiveOutputIndex = -1;
    if (activeCanDriveRelativeStep &&
        (state->ShowStepBaseActiveOutputIndex < 0 ||
            activeOutputIndex < state->ShowStepBaseActiveOutputIndex ||
            activeOutputIndex - state->ShowStepBaseActiveOutputIndex >=
                activeStepWindowBars))
    {
        state->ShowStepBaseActiveOutputIndex = activeOutputIndex;
    }
    const bool firstVisibleCanDriveStep =
        requestedThroughHHMM <= 0 &&
        requestedShowBarsFromStart == 0 &&
        showStartIndex >= 0 &&
        visibleFirstOutputIndex >= showStartIndex - 12 &&
        visibleFirstOutputIndex < outputCount &&
        visibleFirstOutputIndex <= showStartIndex + activeStepWindowBars - 1 &&
        visibleFirstOutputDate == previewReferenceDate;
    if (showModeEnabled)
    {
        if (requestedThroughHHMM > 0)
        {
            showPreviewThroughIndex = FindReviewStartIndexOnDate(sc, builtBars,
                requestedOutputBars, requestedThroughHHMM, previewReferenceDate);
            if (showPreviewThroughIndex < 0)
                showPreviewThroughIndex = MaxInt(0, outputCount - 1);
            showThroughSource = "through-hhmm";
        }
        else if (lookbackModeEnabled)
        {
            effectiveShowBarCount = manualShowBarCount;
            usedManualStep = true;
            if (replayAvailable && replayOutputIsUsable)
            {
                showPreviewThroughIndex = replayOutputIndex;
                usedReplayThrough = true;
                showThroughSource = "lookback-replay";
            }
            else if (requestedShowDriverMode == 0)
            {
                if (pointerClickCanDriveActive && activeOutputIsUsable)
                {
                    state->ShowControlledThroughOutputIndex =
                        activeOutputIndex;
                    showPreviewThroughIndex = activeOutputIndex;
                    usedActiveThrough = true;
                    showThroughSource = "lookback-active-click";
                }
                else if (state->ShowControlledThroughOutputIndex >= 0 &&
                    state->ShowControlledThroughOutputIndex < outputCount)
                {
                    showPreviewThroughIndex =
                        state->ShowControlledThroughOutputIndex;
                    heldPreviousThrough = true;
                    showThroughSource = "lookback-active-click-held";
                }
                else
                {
                    state->ShowControlledThroughOutputIndex = showStartIndex;
                    showPreviewThroughIndex = showStartIndex;
                    usedManualStep = true;
                    showThroughSource = "lookback-active-click-init";
                }
            }
            else if (requestedShowDriverMode == 1)
            {
                // Deterministic SHOW testing driver: Time HHMM chooses the
                // anchor bar, Offset advances the through bar one output bar
                // at a time, and Show Bars Back draws/exports the exact
                // lookback window. Do not use Sierra visible/pixel APIs here;
                // they have reported both stale anchors and the hard data end.
                showPreviewThroughIndex =
                    showStartIndex + requestedShowThroughOffsetBars;
                showThroughSource = "lookback-offset";
            }
            else if (requestedShowDriverMode == 2)
            {
                showPreviewThroughIndex = showStartIndex;
                usedManualStep = true;
                showThroughSource = "lookback-anchor";
            }
            else if (visibleOutputIsUsable)
            {
                showPreviewThroughIndex = visibleOutputIndex;
                usedVisibleThrough = true;
                showThroughSource = "lookback-visible-debug";
            }
            else if (pixelRightOutputIsUsable)
            {
                showPreviewThroughIndex = pixelRightOutputIndex;
                usedVisibleThrough = true;
                showThroughSource = "lookback-pixel-debug";
            }
            else if (!showControlChanged &&
                state->LastShowPreviewThroughIndex >= 0 &&
                state->LastShowPreviewThroughIndex < outputCount)
            {
                showPreviewThroughIndex = state->LastShowPreviewThroughIndex;
                heldPreviousThrough = true;
                showThroughSource = "lookback-visible-debug-held";
            }
            else
            {
                showPreviewThroughIndex = showStartIndex;
                usedManualStep = true;
                showThroughSource = "lookback-visible-debug-miss";
            }
        }
        else if (activeCanDriveStep)
        {
            showPreviewThroughIndex = activeOutputIndex;
            effectiveShowBarCount = activeOutputIndex - showStartIndex + 1;
            usedActiveThrough = true;
            showThroughSource = "active-step";
        }
        else if (activeCanDriveRelativeStep &&
            state->ShowStepBaseActiveOutputIndex >= 0)
        {
            effectiveShowBarCount =
                activeOutputIndex - state->ShowStepBaseActiveOutputIndex + 1;
            showPreviewThroughIndex = showStartIndex +
                effectiveShowBarCount - 1;
            usedRelativeActiveThrough = true;
            showThroughSource = "relative-active-step";
        }
        else if (firstVisibleCanDriveStep)
        {
            showPreviewThroughIndex = MaxInt(showStartIndex,
                visibleFirstOutputIndex);
            effectiveShowBarCount =
                showPreviewThroughIndex - showStartIndex + 1;
            usedVisibleThrough = true;
            showThroughSource = "first-visible-step";
        }
        else if (showStartIndex >= 0)
        {
            showPreviewThroughIndex = showStartIndex;
            effectiveShowBarCount = manualShowBarCount;
            usedManualStep = true;
            showThroughSource = requestedShowBarsFromStart > 0
                ? "lookback-time" : "input-bars";
        }
        else if (!showControlChanged &&
            state->LastShowPreviewThroughIndex >= showStartIndex &&
            state->LastShowPreviewThroughIndex < outputCount)
        {
            showPreviewThroughIndex = state->LastShowPreviewThroughIndex;
            heldPreviousThrough = true;
            showThroughSource = "held";
        }
        else
        {
            showPreviewThroughIndex = MaxInt(0, outputCount - 1);
            showThroughSource = "latest";
        }
    }
    else if (liveModeEnabled)
    {
        // LIVE/replay mode includes the current forming bar so the DOM shows
        // what is happening right now. SHOW mode remains the controlled tester.
        effectiveShowBarCount = manualShowBarCount;
        if (replayAvailable && replayOutputIndex >= 0)
        {
            showPreviewThroughIndex = replayOutputIndex;
            usedReplayThrough = true;
            showThroughSource = "live-replay-forming";
        }
        else
        {
            showPreviewThroughIndex = outputCount - 1;
            usedManualStep = true;
            showThroughSource = "live-forming";
        }
    }
    if (false)
    {
        if (showModeEnabled && requestedShowBarsFromStart <= 0 &&
            showPreviewThroughIndex < showStartIndex)
            showPreviewThroughIndex = MaxInt(0, showStartIndex);
        const int previewLowerBound =
            showModeEnabled && requestedShowBarsFromStart <= 0
                ? MaxInt(0, showStartIndex)
                : 0;
        showPreviewThroughIndex = ClampInt(showPreviewThroughIndex,
            previewLowerBound, MaxInt(0, outputCount - 1));
        if (requestedShowBarsFromStart > 0 || liveModeEnabled)
        {
            showLookbackStartIndex = MaxInt(0,
                showPreviewThroughIndex - manualShowBarCount + 1);
        }
        state->ManualMergeFocusSourceIndex =
            SourceIndexForOutputIndex(builtBars, requestedOutputBars,
                showPreviewThroughIndex);
        state->LastEvaluatedMergeSourceIndex =
            state->ManualMergeFocusSourceIndex;
    }

    if (publishModeEnabled)
    {
        // SHOW/LIVE-path decision trace: confirms the mode is active, the control
        // mapping is live, how many bars were built/output, the resolved
        // reference date and start/through indices, and whether the snapshot
        // write will actually fire. Logged on change or every ~2s heartbeat.
        static int s_lastDbgOutputCount = -2;
        static int s_lastDbgStart = -2;
        static int s_lastDbgThrough = -2;
        static int s_lastDbgRefDate = -2;
        static int64_t s_lastDbgMs = INT64_MIN;
        const int64_t nowMs = ChrisDOMExternal::NowUnixMs();
        const bool changed =
            outputCount != s_lastDbgOutputCount ||
            showStartIndex != s_lastDbgStart ||
            showPreviewThroughIndex != s_lastDbgThrough ||
            previewReferenceDate != s_lastDbgRefDate;
        if (changed || nowMs - s_lastDbgMs >= 2000)
        {
            s_lastDbgOutputCount = outputCount;
            s_lastDbgStart = showStartIndex;
            s_lastDbgThrough = showPreviewThroughIndex;
            s_lastDbgRefDate = previewReferenceDate;
            s_lastDbgMs = nowMs;
            SCString dbg;
            dbg.Format(
                "SHOW/LIVE path: mode=%d hhmm=%d throughHHMM=%d barsBack=%d "
                "driver=%d offset=%d keepRecentRaw=%d secs=%d ctrlMap=%s "
                "arraySize=%d builtBars=%d outputCount=%d outArraySize=%d "
                "visibleLast=%d activeRaw=%d activeOut=%d activeDate=%d "
                "visibleFirst=%d firstOut=%d firstDate=%d "
                "visibleOut=%d visibleDate=%d pixelRightOut=%d "
                "pixelRightDate=%d pixelX=%d activeX=%d lastX=%d "
                "pixelHits=%d pixelL=%d pixelR=%d "
                "replayStatus=%d replayHHMM=%d replayOut=%d replayDate=%d "
                "activeBase=%d lookbackAnchor=%d visibleBase=%d "
                "pointerEvent=%d usedReplay=%s usedVisible=%s usedManual=%s "
                "usedActive=%s usedRelActive=%s held=%s "
                "source=%s refDate=%d startIdx=%d throughIdx=%d willWrite=%s",
                mode, requestedTimeHHMM, requestedThroughHHMM,
                requestedShowBarsFromStart, requestedShowDriverMode,
                requestedShowThroughOffsetBars, requestedShowKeepRecentRawBars,
                effectiveSeconds,
                (state->Control != nullptr) ? "ok" : "FAIL",
                sc.ArraySize, static_cast<int>(builtBars.size()), outputCount,
                sc.OutArraySize, static_cast<int>(sc.IndexOfLastVisibleBar),
                activeRawIndex, activeOutputIndex, activeOutputDate,
                visibleFirstRawIndex, visibleFirstOutputIndex,
                visibleFirstOutputDate,
                visibleOutputIndex, visibleOutputDate,
                pixelRightOutputIndex, pixelRightOutputDate, pixelRightX,
                pixelActiveX, pixelLastOutputX, pixelScanHits,
                pixelLeft, pixelRight,
                sc.ReplayStatus, replayHHMM, replayOutputIndex,
                replayOutputDate,
                requestedShowBarsFromStart > 0
                    ? state->ShowLookbackBaseActiveOutputIndex
                    : state->ShowStepBaseActiveOutputIndex,
                state->ShowLookbackAnchorOutputIndex,
                state->ShowLookbackBaseVisibleOutputIndex,
                pointerEventType,
                usedReplayThrough ? "Y" : "N",
                usedVisibleThrough ? "Y" : "N",
                usedManualStep ? "Y" : "N",
                usedActiveThrough ? "Y" : "N",
                usedRelativeActiveThrough ? "Y" : "N",
                heldPreviousThrough ? "Y" : "N",
                showThroughSource, previewReferenceDate, showStartIndex,
                showPreviewThroughIndex,
                (outputCount > 0) ? "yes" : "NO");
            (void)dbg;
        }
    }

    const int visibleFocusIndex = learnModeEnabled
        ? learnAnchorIndex
        : (publishModeEnabled
            ? showPreviewThroughIndex
            : ResolveVisibleFocusIndex(sc, requestedOutputBars));
    const bool mergePrototypeEnabled =
        true;
    const std::vector<ContextBar>* barsToWrite = &builtBars;
    int barsToWriteMaxOutput = requestedOutputBars;
    int effectiveFocusIndex = visibleFocusIndex;

    const int mergeStartIndex = WriteContextBarsToChart(sc, *barsToWrite,
        barsToWriteMaxOutput, mergePrototypeEnabled,
        state->ManualMergeSessionActive,
        effectiveFocusIndex,
        20,
        true, *state);
    state->LastMergeFocusIndex = visibleFocusIndex;
    state->LastMergeLineIndex = mergeStartIndex;
    state->LastOutputBars = sc.OutArraySize;

    if (showModeEnabled && lookbackModeEnabled &&
        !(replayAvailable && replayOutputIsUsable) &&
        outputCount > 0)
    {
        int postPixelLeft = -1;
        int postPixelRight = -1;
        int postPixelRightX = -1;
        int postPixelActiveX = -1;
        int postPixelLastOutputX = -1;
        int postPixelScanHits = 0;
        const int postPixelRightOutputIndex =
            ResolveRightVisibleOutputIndexFromPixels(sc, builtBars,
                requestedOutputBars, activeOutputIndex, postPixelLeft,
                postPixelRight, postPixelRightX, postPixelActiveX,
                postPixelLastOutputX, postPixelScanHits);

        pixelLeft = postPixelLeft;
        pixelRight = postPixelRight;
        pixelRightX = postPixelRightX;
        pixelActiveX = postPixelActiveX;
        pixelLastOutputX = postPixelLastOutputX;
        pixelScanHits = postPixelScanHits;
        pixelRightOutputIndex = postPixelRightOutputIndex;
        pixelRightOutputDate = DateForOutputIndex(builtBars,
            requestedOutputBars, pixelRightOutputIndex);

        SCString postDbg;
        postDbg.Format(
            "SHOW post-pixel diagnostic only: source=%s postOut=%d postDate=%d "
            "postX=%d activeX=%d lastX=%d hits=%d pixelL=%d pixelR=%d "
            "startIdx=%d throughIdx=%d",
            showThroughSource, pixelRightOutputIndex, pixelRightOutputDate,
            pixelRightX, pixelActiveX, pixelLastOutputX, pixelScanHits,
            pixelLeft, pixelRight, showLookbackStartIndex,
            showPreviewThroughIndex);
        (void)postDbg;
    }

    if (publishModeEnabled && outputCount > 0)
    {
        MergePreviewTraceContext trace = {};
        trace.RequestedShowBarsFromStart = requestedShowBarsFromStart;
        trace.EffectiveShowBarsFromStart = effectiveShowBarCount;
        trace.ShowDriverMode = requestedShowDriverMode;
        trace.ShowThroughOffsetBars = requestedShowThroughOffsetBars;
        trace.VisibleFirstRawIndex = visibleFirstRawIndex;
        trace.VisibleFirstOutputIndex = visibleFirstOutputIndex;
        trace.VisibleLastRawIndex = visibleRawIndex;
        trace.VisibleLastOutputIndex = visibleOutputIndex;
        trace.PixelRightOutputIndex = pixelRightOutputIndex;
        trace.PixelRightX = pixelRightX;
        trace.PixelActiveX = pixelActiveX;
        trace.PixelLastOutputX = pixelLastOutputX;
        trace.PixelScanHits = pixelScanHits;
        trace.PixelLeft = pixelLeft;
        trace.PixelRight = pixelRight;
        trace.ReplayStatus = sc.ReplayStatus;
        trace.ReplayHHMM = replayHHMM;
        trace.ReplayOutputIndex = replayOutputIndex;
        trace.ActiveBaseOutputIndex = requestedShowBarsFromStart > 0
            ? state->ShowLookbackBaseActiveOutputIndex
            : state->ShowStepBaseActiveOutputIndex;
        trace.LookbackAnchorOutputIndex =
            state->ShowLookbackAnchorOutputIndex;
        trace.VisibleBaseOutputIndex =
            state->ShowLookbackBaseVisibleOutputIndex;
        trace.PointerEventType = pointerEventType;
        trace.SierraArraySize = sc.ArraySize;
        trace.SierraOutArraySize = sc.OutArraySize;
        WriteMergePreviewSnapshot(sc, builtBars, requestedOutputBars,
            effectiveSeconds, requestedTimeHHMM, previewReferenceDate,
            showPreviewThroughIndex, requestedThroughHHMM,
            effectiveShowBarCount, requestedShowKeepRecentRawBars,
            activeRawIndex, activeOutputIndex, showThroughSource, trace);
    }
    else if (learnModeEnabled && learnAnchorIndex >= 0)
    {
        MergePreviewTraceContext trace = {};
        trace.RequestedShowBarsFromStart = 0;
        trace.EffectiveShowBarsFromStart = 0;
        trace.ShowDriverMode = requestedShowDriverMode;
        trace.ShowThroughOffsetBars = requestedShowThroughOffsetBars;
        trace.ReplayStatus = sc.ReplayStatus;
        trace.SierraArraySize = sc.ArraySize;
        trace.SierraOutArraySize = sc.OutArraySize;
        WriteMergePreviewSnapshot(sc, builtBars, requestedOutputBars,
            effectiveSeconds, requestedTimeHHMM, previewReferenceDate,
            learnAnchorIndex, 0, 0, requestedShowKeepRecentRawBars,
            -1, -1, "learn", trace);
    }

    if (learnModeEnabled && learnAnchorIndex >= 0 &&
        learnAnchorIndex < sc.OutArraySize)
    {
        sc.ScrollToDateTime = sc.DateTimeOut[learnAnchorIndex];
    }
    else if (showModeEnabled && showControlChanged &&
        showStartIndex >= 0 && showStartIndex < sc.OutArraySize)
    {
        sc.ScrollToDateTime = sc.DateTimeOut[showStartIndex];
    }
    else if (state->AutoReviewActive && state->AutoReviewIndex >= 0 &&
        state->AutoReviewIndex < sc.OutArraySize)
    {
        sc.ScrollToDateTime = sc.DateTimeOut[state->AutoReviewIndex];
    }

    SCString graphName;
    graphName.Format("01_DOM_LIVE %ds (%s)",
        effectiveSeconds, BUILD);
    sc.GraphName = graphName;

    (void)mergeStartIndex;

    state->LastMode = mode;
    state->LastRequestedHHMM = requestedTimeHHMM;
    state->LastRequestedThroughHHMM = requestedThroughHHMM;
    state->LastRequestedShowBarsFromStart = requestedShowBarsFromStart;
    state->LastRequestedShowKeepRecentRawBars =
        requestedShowKeepRecentRawBars;
    state->LastRequestedShowDriverMode = requestedShowDriverMode;
    state->LastRequestedShowThroughOffsetBars =
        requestedShowThroughOffsetBars;
    state->LastShowPreviewThroughIndex = publishModeEnabled
        ? showPreviewThroughIndex
        : -1;
}

namespace ChrisDOMExternalLevels
{
    static constexpr const char* BUILD = "BUILD_002_LABELS_CHANNELS";
    static constexpr const char* LABELS_MAPPING_NAME =
        "Local\\ChrisStudies_DOMLabels_v1";
    static constexpr const char* LABELS_MAPPING_NAME_ES =
        "Local\\ChrisStudies_DOMLabels_v1_ES";
    static constexpr uint32_t LABELS_LAYOUT_VERSION = 1;
    static constexpr int LABEL_SLOT_COUNT = 64;
    static constexpr int PKEY_LEVELS_STATE = 701;

    enum LabelKind
    {
        LABEL_PD = 1,
        LABEL_ON = 2,
        LABEL_PM = 3,
        LABEL_WEEK = 4
    };

    struct ProfileRow
    {
        int PriceInTicks = 0;
        double Volume = 0.0;

        ProfileRow() = default;
        ProfileRow(const int ticks, const double volume)
            : PriceInTicks(ticks), Volume(volume) {}
    };

    struct SessionProfile
    {
        int Date = 0;
        int FirstBar = -1;
        int LastBar = -1;
        bool HasBars = false;
        bool HasProfile = false;
        double Open = 0.0;
        double High = 0.0;
        double Low = 0.0;
        double Close = 0.0;
        double TotalVolume = 0.0;
        double POC = 0.0;
        double VAH = 0.0;
        double VAL = 0.0;
        std::vector<ProfileRow> Rows;
    };

    struct ContextDay
    {
        int Date = 0;
        SessionProfile Rth;
        SessionProfile Overnight;
        SessionProfile Premarket;
    };

    struct WeeklyLevels
    {
        bool HasBars = false;
        bool HasProfile = false;
        double High = 0.0;
        double Low = 0.0;
        double Close = 0.0;
        double POC = 0.0;
        double VAH = 0.0;
        double VAL = 0.0;
    };

    struct LabelSlot
    {
        double Price;
        int32_t Kind;
        int32_t Strength;
        char Label[32];
        int32_t ColorRgb;
        int32_t Reserved;
        uint8_t ReservedBytes[8];
    };

    struct LabelsMapping
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t Count;
        int64_t UpdateUnixMs;
        double TickSize;
        char Symbol[32];
        uint8_t Reserved[64];
        LabelSlot Slots[LABEL_SLOT_COUNT];
    };

    static_assert(sizeof(LabelSlot) == 64,
        "DOM label slot protocol must stay 64 bytes.");
    static_assert(sizeof(LabelsMapping) == 128 + LABEL_SLOT_COUNT * 64,
        "DOM label mapping protocol size changed.");

    struct LevelLabel
    {
        double Price = 0.0;
        int Kind = 0;
        int Strength = 0;
        int ColorRgb = 0;
        char Text[32] = {};
    };

    struct LevelsState
    {
        HANDLE MappingHandle = nullptr;
        LabelsMapping* Mapping = nullptr;
        int64_t LastPublishMs = 0;
        char MappingName[96] = {};
    };

    static int ClampIntLocal(const int value, const int low, const int high)
    {
        if (value < low)
            return low;
        if (value > high)
            return high;
        return value;
    }

    static double ClampDoubleLocal(const double value, const double low,
        const double high)
    {
        if (value < low)
            return low;
        if (value > high)
            return high;
        return value;
    }

    static int HhmmToMinute(const int hhmm)
    {
        const int h = ClampIntLocal(hhmm / 100, 0, 23);
        const int m = ClampIntLocal(hhmm % 100, 0, 59);
        return h * 60 + m;
    }

    static int MinuteOfDay(const SCDateTime& dt)
    {
        return dt.GetHour() * 60 + dt.GetMinute();
    }

    static bool IsMinuteInSession(const int minuteOfDay,
        const int startMinute, const int endMinuteExclusive)
    {
        if (endMinuteExclusive > startMinute)
        {
            return minuteOfDay >= startMinute
                && minuteOfDay < endMinuteExclusive;
        }

        return minuteOfDay >= startMinute
            || minuteOfDay < endMinuteExclusive;
    }

    static bool IsLeapYear(const int year)
    {
        if ((year % 400) == 0)
            return true;
        if ((year % 100) == 0)
            return false;
        return (year % 4) == 0;
    }

    static int DaysInMonth(const int year, const int month)
    {
        static const int daysByMonth[12] =
            {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
        if (month == 2 && IsLeapYear(year))
            return 29;
        if (month < 1 || month > 12)
            return 30;
        return daysByMonth[month - 1];
    }

    static int NextDateInt(const int yyyymmdd)
    {
        int year = yyyymmdd / 10000;
        int month = (yyyymmdd / 100) % 100;
        int day = yyyymmdd % 100;

        ++day;
        if (day > DaysInMonth(year, month))
        {
            day = 1;
            ++month;
            if (month > 12)
            {
                month = 1;
                ++year;
            }
        }

        return year * 10000 + month * 100 + day;
    }

    static int PrevDateInt(const int yyyymmdd)
    {
        int year = yyyymmdd / 10000;
        int month = (yyyymmdd / 100) % 100;
        int day = yyyymmdd % 100;

        --day;
        if (day < 1)
        {
            --month;
            if (month < 1)
            {
                month = 12;
                --year;
            }
            day = DaysInMonth(year, month);
        }

        return year * 10000 + month * 100 + day;
    }

    static int DayOfWeekMonday0(const int yyyymmdd)
    {
        int y = yyyymmdd / 10000;
        int m = (yyyymmdd / 100) % 100;
        const int d = yyyymmdd % 100;
        if (m < 3)
        {
            m += 12;
            --y;
        }

        const int k = y % 100;
        const int j = y / 100;
        const int h = (d + (13 * (m + 1)) / 5 + k + k / 4
            + j / 4 + 5 * j) % 7;
        const int sunday0 = (h + 6) % 7;
        return (sunday0 + 6) % 7;
    }

    static int WeekStartDateInt(int yyyymmdd)
    {
        const int back = DayOfWeekMonday0(yyyymmdd);
        for (int i = 0; i < back; ++i)
            yyyymmdd = PrevDateInt(yyyymmdd);
        return yyyymmdd;
    }

    static bool SymbolStartsWith(const char* symbol, const char* prefix)
    {
        if (symbol == nullptr || prefix == nullptr)
            return false;

        while (*prefix != '\0')
        {
            if (*symbol == '\0' || *symbol != *prefix)
                return false;
            ++symbol;
            ++prefix;
        }
        return true;
    }

    static bool IsIndexFutureSymbol(const char* symbol)
    {
        if (symbol == nullptr || symbol[0] == '\0')
            return true;

        return SymbolStartsWith(symbol, "NQ")
            || SymbolStartsWith(symbol, "MNQ")
            || SymbolStartsWith(symbol, "ES")
            || SymbolStartsWith(symbol, "MES")
            || SymbolStartsWith(symbol, "YM")
            || SymbolStartsWith(symbol, "MYM")
            || SymbolStartsWith(symbol, "RTY")
            || SymbolStartsWith(symbol, "M2K");
    }

    static const char* MappingNameForSymbol(const char* symbol)
    {
        if (SymbolStartsWith(symbol, "ES")
            || SymbolStartsWith(symbol, "MES"))
        {
            return LABELS_MAPPING_NAME_ES;
        }
        return LABELS_MAPPING_NAME;
    }

    static int64_t NowUnixMs()
    {
        FILETIME fileTime = {};
        GetSystemTimeAsFileTime(&fileTime);

        ULARGE_INTEGER value = {};
        value.LowPart = fileTime.dwLowDateTime;
        value.HighPart = fileTime.dwHighDateTime;

        static constexpr uint64_t WINDOWS_TO_UNIX_100NS =
            116444736000000000ULL;
        if (value.QuadPart <= WINDOWS_TO_UNIX_100NS)
            return 0;

        return static_cast<int64_t>(
            (value.QuadPart - WINDOWS_TO_UNIX_100NS) / 10000ULL);
    }

    static void CopyAscii(char* dest, const int destSize, const char* source)
    {
        if (dest == nullptr || destSize <= 0)
            return;
        std::memset(dest, 0, static_cast<size_t>(destSize));
        if (source == nullptr)
            return;
        std::strncpy(dest, source, static_cast<size_t>(destSize - 1));
    }

    static double RoundToTick(const double price, const double tickSize)
    {
        if (price <= 0.0 || tickSize <= 0.0)
            return 0.0;
        return std::floor(price / tickSize + 0.5) * tickSize;
    }

    static ContextDay& GetOrAddDay(std::vector<ContextDay>& days,
        const int date)
    {
        for (size_t i = 0; i < days.size(); ++i)
        {
            if (days[i].Date == date)
                return days[i];
        }

        ContextDay day;
        day.Date = date;
        day.Rth.Date = date;
        day.Overnight.Date = date;
        day.Premarket.Date = date;
        days.push_back(day);
        return days.back();
    }

    static void AddOrAccumulateRow(std::vector<ProfileRow>& rows,
        const int priceInTicks, const double volume)
    {
        if (volume <= 0.0)
            return;

        int lo = 0;
        int hi = static_cast<int>(rows.size());
        while (lo < hi)
        {
            const int mid = lo + (hi - lo) / 2;
            if (rows[mid].PriceInTicks < priceInTicks)
                lo = mid + 1;
            else
                hi = mid;
        }

        if (lo < static_cast<int>(rows.size())
            && rows[lo].PriceInTicks == priceInTicks)
        {
            rows[lo].Volume += volume;
        }
        else
        {
            rows.insert(rows.begin() + lo,
                ProfileRow(priceInTicks, volume));
        }
    }

    static void AddBarToProfile(SCStudyInterfaceRef& sc,
        SessionProfile& profile, const int barIndex)
    {
        if (barIndex < 0 || barIndex >= sc.ArraySize)
            return;

        const double open = static_cast<double>(sc.Open[barIndex]);
        const double high = static_cast<double>(sc.High[barIndex]);
        const double low = static_cast<double>(sc.Low[barIndex]);
        const double close = static_cast<double>(sc.Close[barIndex]);

        if (!profile.HasBars)
        {
            profile.FirstBar = barIndex;
            profile.Open = open;
            profile.High = high;
            profile.Low = low;
            profile.Rows.reserve(256);
        }

        profile.HasBars = true;
        profile.LastBar = barIndex;
        if (high > profile.High)
            profile.High = high;
        if (low < profile.Low)
            profile.Low = low;
        profile.Close = close;

        if (sc.VolumeAtPriceForBars == nullptr)
            return;

        const int levels =
            sc.VolumeAtPriceForBars->GetSizeAtBarIndex(barIndex);
        for (int level = 0; level < levels; ++level)
        {
            const s_VolumeAtPriceV2* vap = nullptr;
            if (!sc.VolumeAtPriceForBars->GetVAPElementAtIndex(barIndex,
                level, &vap) || vap == nullptr)
            {
                continue;
            }

            const double volume = static_cast<double>(vap->AskVolume)
                + static_cast<double>(vap->BidVolume);
            AddOrAccumulateRow(profile.Rows, vap->PriceInTicks, volume);
        }
    }

    static bool FinalizeProfile(SessionProfile& profile,
        const double tickSize, const double valueAreaPercent)
    {
        profile.HasProfile = false;
        profile.TotalVolume = 0.0;
        profile.POC = 0.0;
        profile.VAH = 0.0;
        profile.VAL = 0.0;

        if (!profile.HasBars || profile.Rows.empty() || tickSize <= 0.0)
            return false;

        double maxVolume = 0.0;
        int pocIndex = -1;
        const double midPrice = (profile.High + profile.Low) * 0.5;
        const int midTicks =
            static_cast<int>(std::floor(midPrice / tickSize + 0.5));
        int bestDistance = 2147483647;

        for (int i = 0; i < static_cast<int>(profile.Rows.size()); ++i)
        {
            const double volume = profile.Rows[i].Volume;
            profile.TotalVolume += volume;
            const int distance =
                std::abs(profile.Rows[i].PriceInTicks - midTicks);
            if (volume > maxVolume
                || (volume == maxVolume && distance < bestDistance))
            {
                maxVolume = volume;
                pocIndex = i;
                bestDistance = distance;
            }
        }

        if (pocIndex < 0 || profile.TotalVolume <= 0.0)
            return false;

        const double targetVolume = profile.TotalVolume
            * ClampDoubleLocal(valueAreaPercent / 100.0, 0.01, 1.0);
        double valueAreaVolume = profile.Rows[pocIndex].Volume;
        int lowIndex = pocIndex;
        int highIndex = pocIndex;

        while (valueAreaVolume < targetVolume
            && (lowIndex > 0
                || highIndex + 1 < static_cast<int>(profile.Rows.size())))
        {
            const double lowerVolume = lowIndex > 0
                ? profile.Rows[lowIndex - 1].Volume : -1.0;
            const double higherVolume =
                highIndex + 1 < static_cast<int>(profile.Rows.size())
                ? profile.Rows[highIndex + 1].Volume : -1.0;

            if (higherVolume >= lowerVolume)
            {
                if (highIndex + 1
                    < static_cast<int>(profile.Rows.size()))
                {
                    ++highIndex;
                    valueAreaVolume += higherVolume;
                }
                else if (lowIndex > 0)
                {
                    --lowIndex;
                    valueAreaVolume += lowerVolume;
                }
            }
            else
            {
                if (lowIndex > 0)
                {
                    --lowIndex;
                    valueAreaVolume += lowerVolume;
                }
                else if (highIndex + 1
                    < static_cast<int>(profile.Rows.size()))
                {
                    ++highIndex;
                    valueAreaVolume += higherVolume;
                }
            }
        }

        profile.POC = static_cast<double>(
            profile.Rows[pocIndex].PriceInTicks) * tickSize;
        profile.VAH = static_cast<double>(
            profile.Rows[highIndex].PriceInTicks) * tickSize;
        profile.VAL = static_cast<double>(
            profile.Rows[lowIndex].PriceInTicks) * tickSize;
        profile.HasProfile = true;
        return true;
    }

    static void FinalizeAllProfiles(std::vector<ContextDay>& days,
        const double tickSize, const double valueAreaPercent)
    {
        for (size_t i = 0; i < days.size(); ++i)
        {
            FinalizeProfile(days[i].Rth, tickSize, valueAreaPercent);
            FinalizeProfile(days[i].Overnight, tickSize, valueAreaPercent);
            FinalizeProfile(days[i].Premarket, tickSize, valueAreaPercent);
        }
    }

    static void BuildProfiles(SCStudyInterfaceRef& sc,
        std::vector<ContextDay>& days, const bool futuresMode,
        const int rthStartMinute, const int rthEndMinuteExclusive,
        const int futuresOvernightStartMinute,
        const int stockPremarketStartMinute, const int premarketStartMinute)
    {
        days.clear();
        days.reserve(16);

        for (int i = 0; i < sc.ArraySize; ++i)
        {
            const SCDateTime& dt = sc.BaseDateTimeIn[i];
            const int calendarDate = dt.GetDate();
            const int minute = MinuteOfDay(dt);

            if (IsMinuteInSession(minute, rthStartMinute,
                rthEndMinuteExclusive))
            {
                ContextDay& day = GetOrAddDay(days, calendarDate);
                AddBarToProfile(sc, day.Rth, i);
            }

            if (futuresMode)
            {
                if (minute >= futuresOvernightStartMinute
                    || minute < rthStartMinute)
                {
                    const int contextDate =
                        minute >= futuresOvernightStartMinute
                        ? NextDateInt(calendarDate) : calendarDate;
                    ContextDay& day = GetOrAddDay(days, contextDate);
                    AddBarToProfile(sc, day.Overnight, i);
                }
            }
            else if (minute >= stockPremarketStartMinute
                && minute < rthStartMinute)
            {
                ContextDay& day = GetOrAddDay(days, calendarDate);
                AddBarToProfile(sc, day.Overnight, i);
            }

            if (minute >= premarketStartMinute && minute < rthStartMinute)
            {
                ContextDay& day = GetOrAddDay(days, calendarDate);
                AddBarToProfile(sc, day.Premarket, i);
            }
        }
    }

    static const SessionProfile* FindDayProfile(
        const std::vector<ContextDay>& days, const int date,
        const int profileType)
    {
        for (size_t i = 0; i < days.size(); ++i)
        {
            if (days[i].Date != date)
                continue;

            if (profileType == 0)
                return &days[i].Rth;
            if (profileType == 1)
                return &days[i].Overnight;
            return &days[i].Premarket;
        }

        return nullptr;
    }

    static const SessionProfile* FindPriorRthProfile(
        const std::vector<ContextDay>& days, const int date)
    {
        const SessionProfile* best = nullptr;
        int bestDate = 0;
        for (size_t i = 0; i < days.size(); ++i)
        {
            if (days[i].Date < date && days[i].Rth.HasBars
                && days[i].Date > bestDate)
            {
                best = &days[i].Rth;
                bestDate = days[i].Date;
            }
        }

        return best;
    }

    static WeeklyLevels BuildPriorWeekLevels(SCStudyInterfaceRef& sc,
        const int contextDate, const double tickSize,
        const double valueAreaPercent)
    {
        WeeklyLevels result;
        SessionProfile profile;
        profile.Date = contextDate;
        const int currentWeekStart = WeekStartDateInt(contextDate);
        int previousWeekStart = currentWeekStart;
        for (int i = 0; i < 7; ++i)
            previousWeekStart = PrevDateInt(previousWeekStart);

        for (int i = 0; i < sc.ArraySize; ++i)
        {
            const int date = sc.BaseDateTimeIn[i].GetDate();
            if (date < previousWeekStart || date >= currentWeekStart)
                continue;

            AddBarToProfile(sc, profile, i);
        }

        if (!profile.HasBars)
            return result;

        FinalizeProfile(profile, tickSize, valueAreaPercent);
        result.HasBars = true;
        result.HasProfile = profile.HasProfile;
        result.High = profile.High;
        result.Low = profile.Low;
        result.Close = profile.Close;
        result.POC = profile.POC;
        result.VAH = profile.VAH;
        result.VAL = profile.VAL;
        return result;
    }

    static void AddLabel(std::vector<LevelLabel>& labels,
        const char* text, const double price, const int kind,
        const int strength, const int colorRgb, const double tickSize)
    {
        if (labels.size() >= LABEL_SLOT_COUNT || price <= 0.0)
            return;

        LevelLabel label;
        label.Price = RoundToTick(price, tickSize);
        if (label.Price <= 0.0)
            return;
        label.Kind = kind;
        label.Strength = strength;
        label.ColorRgb = colorRgb;
        CopyAscii(label.Text, static_cast<int>(sizeof(label.Text)), text);
        labels.push_back(label);
    }

    static void DisableAndCloseMapping(LevelsState& state)
    {
        if (state.Mapping != nullptr)
        {
            uint32_t seq = state.Mapping->Sequence + 1u;
            if ((seq & 1u) == 0)
                ++seq;
            state.Mapping->Sequence = seq;
            state.Mapping->Enabled = 0;
            state.Mapping->Count = 0;
            MemoryBarrier();
            state.Mapping->Sequence = seq + 1u;
            UnmapViewOfFile(state.Mapping);
            state.Mapping = nullptr;
        }
        if (state.MappingHandle != nullptr)
        {
            CloseHandle(state.MappingHandle);
            state.MappingHandle = nullptr;
        }
        state.MappingName[0] = '\0';
    }

    static bool EnsureMapping(LevelsState& state, const char* mappingName)
    {
        if (mappingName == nullptr || mappingName[0] == '\0')
            mappingName = LABELS_MAPPING_NAME;

        if (state.Mapping != nullptr
            && std::strcmp(state.MappingName, mappingName) == 0)
            return true;

        if (state.Mapping != nullptr || state.MappingHandle != nullptr)
            DisableAndCloseMapping(state);

        state.MappingHandle = CreateFileMappingA(INVALID_HANDLE_VALUE,
            nullptr, PAGE_READWRITE, 0, sizeof(LabelsMapping),
            mappingName);
        if (state.MappingHandle == nullptr)
            return false;

        state.Mapping = static_cast<LabelsMapping*>(MapViewOfFile(
            state.MappingHandle, FILE_MAP_ALL_ACCESS, 0, 0,
            sizeof(LabelsMapping)));
        if (state.Mapping == nullptr)
        {
            CloseHandle(state.MappingHandle);
            state.MappingHandle = nullptr;
            return false;
        }

        std::memset(state.Mapping, 0, sizeof(LabelsMapping));
        state.Mapping->LayoutVersion = LABELS_LAYOUT_VERSION;
        CopyAscii(state.MappingName, static_cast<int>(sizeof(state.MappingName)),
            mappingName);
        state.LastPublishMs = 0;
        return true;
    }

    static void CloseState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_LEVELS_STATE);
        LevelsState* state = static_cast<LevelsState*>(pointer);
        if (state == nullptr)
            return;

        DisableAndCloseMapping(*state);
        delete state;
        pointer = nullptr;
    }

    static LevelsState* GetState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_LEVELS_STATE);
        if (pointer == nullptr)
            pointer = new LevelsState();
        return static_cast<LevelsState*>(pointer);
    }

    static void PublishLabels(SCStudyInterfaceRef& sc,
        LabelsMapping& mapping, const std::vector<LevelLabel>& labels,
        const double tickSize)
    {
        uint32_t seq = mapping.Sequence + 1u;
        if ((seq & 1u) == 0)
            ++seq;
        mapping.Sequence = seq;
        MemoryBarrier();

        mapping.LayoutVersion = LABELS_LAYOUT_VERSION;
        mapping.Enabled = 1;
        const int publishCount =
            static_cast<int>(labels.size()) < LABEL_SLOT_COUNT
            ? static_cast<int>(labels.size()) : LABEL_SLOT_COUNT;
        mapping.Count = static_cast<uint32_t>(publishCount);
        mapping.UpdateUnixMs = NowUnixMs();
        mapping.TickSize = tickSize;
        CopyAscii(mapping.Symbol, static_cast<int>(sizeof(mapping.Symbol)),
            sc.Symbol.GetChars());

        for (int i = 0; i < LABEL_SLOT_COUNT; ++i)
            std::memset(&mapping.Slots[i], 0, sizeof(LabelSlot));

        for (int i = 0; i < static_cast<int>(mapping.Count); ++i)
        {
            mapping.Slots[i].Price = labels[i].Price;
            mapping.Slots[i].Kind = labels[i].Kind;
            mapping.Slots[i].Strength = labels[i].Strength;
            CopyAscii(mapping.Slots[i].Label,
                static_cast<int>(sizeof(mapping.Slots[i].Label)),
                labels[i].Text);
            mapping.Slots[i].ColorRgb = labels[i].ColorRgb;
        }

        MemoryBarrier();
        mapping.Sequence = seq + 1u;
    }
}

SCSFExport scsf_ChrisStudies_DOM_external_Levels(SCStudyInterfaceRef sc)
{
    using namespace ChrisDOMExternalLevels;

    if (sc.SetDefaults)
    {
        sc.GraphName = "03_DOM_LABELS";
        sc.StudyDescription =
            "LIVE shared-memory label feed for DOM daily, value-area, "
            "premarket/overnight, and weekly levels. No inputs and no logs.";
        sc.AutoLoop = 0;
        sc.GraphRegion = 0;
        sc.ValueFormat = VALUEFORMAT_INHERITED;
        sc.UpdateAlways = 1;
        sc.ChartUpdateIntervalInMilliseconds = 1000;
        sc.MaintainVolumeAtPriceData = 1;
        sc.FreeDLL = 0;
        for (int i = 0; i < 64; ++i)
            sc.Input[i].Name = "";
        return;
    }

    if (sc.LastCallToFunction)
    {
        CloseState(sc);
        return;
    }

    if (sc.ArraySize <= 0)
        return;

    LevelsState* state = GetState(sc);
    const char* mappingName = MappingNameForSymbol(sc.Symbol.GetChars());
    if (state == nullptr || !EnsureMapping(*state, mappingName))
        return;

    const int64_t nowMs = NowUnixMs();
    if (!sc.IsFullRecalculation && state->LastPublishMs > 0
        && nowMs - state->LastPublishMs < 700)
    {
        return;
    }
    state->LastPublishMs = nowMs;

    const bool futuresMode = IsIndexFutureSymbol(sc.Symbol.GetChars());
    const int rthStartMinute = HhmmToMinute(930);
    const int rthEndMinuteExclusive = futuresMode
        ? HhmmToMinute(1615) : HhmmToMinute(1600);
    const int futuresOvernightStartMinute = HhmmToMinute(1800);
    const int stockPremarketStartMinute = HhmmToMinute(400);
    const int premarketStartMinute = HhmmToMinute(400);
    const double valueAreaPercent = 70.0;
    const double tickSize =
        sc.TickSize > 0.0 ? static_cast<double>(sc.TickSize) : 0.25;

    std::vector<ContextDay> days;
    BuildProfiles(sc, days, futuresMode, rthStartMinute,
        rthEndMinuteExclusive, futuresOvernightStartMinute,
        stockPremarketStartMinute, premarketStartMinute);
    FinalizeAllProfiles(days, tickSize, valueAreaPercent);

    const int lastIndex = sc.ArraySize - 1;
    const SCDateTime& dt = sc.BaseDateTimeIn[lastIndex];
    int contextDate = dt.GetDate();
    const int minute = MinuteOfDay(dt);
    if (futuresMode
        && !IsMinuteInSession(minute, rthStartMinute,
            rthEndMinuteExclusive)
        && minute >= futuresOvernightStartMinute)
    {
        contextDate = NextDateInt(contextDate);
    }

    const SessionProfile* priorRth = FindPriorRthProfile(days, contextDate);
    const SessionProfile* overnight = FindDayProfile(days, contextDate, 1);
    const SessionProfile* premarket = FindDayProfile(days, contextDate, 2);
    const SessionProfile* preSession = overnight != nullptr && overnight->HasBars
        ? overnight : premarket;
    const WeeklyLevels priorWeek = BuildPriorWeekLevels(sc, contextDate,
        tickSize, valueAreaPercent);

    std::vector<LevelLabel> labels;
    labels.reserve(LABEL_SLOT_COUNT);
    if (priorRth != nullptr && priorRth->HasBars)
    {
        AddLabel(labels, "HIGH", priorRth->High, LABEL_PD, 100,
            RGB(0, 255, 0), tickSize);
        AddLabel(labels, "LOW", priorRth->Low, LABEL_PD, 100,
            RGB(255, 0, 0), tickSize);
        AddLabel(labels, "CLOSE", priorRth->Close, LABEL_PD, 90,
            RGB(255, 128, 0), tickSize);
        if (priorRth->HasProfile)
        {
            AddLabel(labels, "Val HI", priorRth->VAH, LABEL_PD, 80,
                RGB(0, 175, 0), tickSize);
            AddLabel(labels, "POC", priorRth->POC, LABEL_PD, 85,
                RGB(255, 255, 0), tickSize);
            AddLabel(labels, "Val LO", priorRth->VAL, LABEL_PD, 80,
                RGB(175, 0, 0), tickSize);
        }
    }

    if (preSession != nullptr && preSession->HasBars)
    {
        AddLabel(labels, "preHI", preSession->High, LABEL_ON, 85,
            RGB(0, 128, 0), tickSize);
        AddLabel(labels, "preLO", preSession->Low, LABEL_ON, 85,
            RGB(128, 0, 0), tickSize);
        if (preSession->HasProfile)
        {
            AddLabel(labels, "preVALHi", preSession->VAH, LABEL_ON, 70,
                RGB(0, 150, 0), tickSize);
            AddLabel(labels, "prePOC", preSession->POC, LABEL_ON, 75,
                RGB(0, 255, 255), tickSize);
            AddLabel(labels, "preVALLo", preSession->VAL, LABEL_ON, 70,
                RGB(150, 0, 0), tickSize);
        }
    }

    if (priorWeek.HasBars)
    {
        if (priorWeek.HasProfile)
        {
            AddLabel(labels, "wValue HI", priorWeek.VAH, LABEL_WEEK, 80,
                RGB(0, 255, 0), tickSize);
            AddLabel(labels, "wValue POC", priorWeek.POC, LABEL_WEEK, 85,
                RGB(255, 255, 0), tickSize);
            AddLabel(labels, "wValue LO", priorWeek.VAL, LABEL_WEEK, 80,
                RGB(255, 0, 0), tickSize);
        }
        AddLabel(labels, "wHIGH", priorWeek.High, LABEL_WEEK, 95,
            RGB(0, 255, 0), tickSize);
        AddLabel(labels, "wLOW", priorWeek.Low, LABEL_WEEK, 95,
            RGB(255, 0, 0), tickSize);
        AddLabel(labels, "wCLOSE", priorWeek.Close, LABEL_WEEK, 85,
            RGB(255, 128, 0), tickSize);
    }

    PublishLabels(sc, *state->Mapping, labels, tickSize);

    SCString graphName;
    graphName.Format("03_DOM_LABELS (%s)", BUILD);
    sc.GraphName = graphName;
}

namespace ChrisDOMExternalEtfLevels
{
    static constexpr const char* BUILD = "BUILD_003_ETF_LEVEL_CHANNELS";
    static constexpr const char* MAPPING_NAME =
        "Local\\ChrisStudies_DOMEtfLevels_v1";
    static constexpr const char* MAPPING_NAME_ES =
        "Local\\ChrisStudies_DOMEtfLevels_v1_ES";
    static constexpr uint32_t LAYOUT_VERSION = 1;
    static constexpr int SLOT_COUNT = 64;
    static constexpr int PKEY_STATE = 702;
    static constexpr int LEVELS_EACH_SIDE = 31;
    static constexpr double LEVEL_STEP = 0.50;
    static constexpr int RATIO_UPDATE_MS = 5000;
    static constexpr double MIN_PROJECTED_MOVE_POINTS = 0.50;

    struct LevelSlot
    {
        double Price;
        int32_t Kind;
        int32_t Strength;
        char Label[32];
        int32_t ColorRgb;
        int32_t Reserved;
        uint8_t ReservedBytes[8];
    };

    struct LevelsMapping
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t Count;
        int64_t UpdateUnixMs;
        double TickSize;
        char Symbol[32];
        uint8_t Reserved[64];
        LevelSlot Slots[SLOT_COUNT];
    };

    static_assert(sizeof(LevelSlot) == 64,
        "DOM ETF level slot protocol must stay 64 bytes.");
    static_assert(sizeof(LevelsMapping) == 128 + SLOT_COUNT * 64,
        "DOM ETF level mapping protocol size changed.");

    struct LevelLabel
    {
        double Price = 0.0;
        int Kind = 0;
        int Strength = 0;
        int ColorRgb = 0;
        char Text[32] = {};
    };

    struct State
    {
        HANDLE MappingHandle = nullptr;
        LevelsMapping* Mapping = nullptr;
        double ActiveRatio = 0.0;
        int64_t LastRatioCheckMs = 0;
        char MappingName[96] = {};
    };

    static int64_t NowUnixMs()
    {
        FILETIME fileTime = {};
        GetSystemTimeAsFileTime(&fileTime);

        ULARGE_INTEGER value = {};
        value.LowPart = fileTime.dwLowDateTime;
        value.HighPart = fileTime.dwHighDateTime;

        static constexpr uint64_t WINDOWS_TO_UNIX_100NS =
            116444736000000000ULL;
        if (value.QuadPart <= WINDOWS_TO_UNIX_100NS)
            return 0;

        return static_cast<int64_t>(
            (value.QuadPart - WINDOWS_TO_UNIX_100NS) / 10000ULL);
    }

    static void CopyAscii(char* dest, const int destSize, const char* source)
    {
        if (dest == nullptr || destSize <= 0)
            return;
        std::memset(dest, 0, static_cast<size_t>(destSize));
        if (source == nullptr)
            return;
        std::strncpy(dest, source, static_cast<size_t>(destSize - 1));
    }

    static double RoundToTick(const double price, const double tickSize)
    {
        if (price <= 0.0 || tickSize <= 0.0)
            return 0.0;
        return std::floor(price / tickSize + 0.5) * tickSize;
    }

    static double RoundToStep(double value, double step)
    {
        if (step <= 0.0)
            return value;
        return std::floor(value / step + 0.5) * step;
    }

    static bool IsMultiple(double value, double step)
    {
        if (step <= 0.0)
            return false;
        const double nearest = std::floor(value / step + 0.5) * step;
        return std::fabs(value - nearest) < 0.000001;
    }

    static bool SymbolStartsWith(const char* symbol, const char* prefix)
    {
        if (symbol == nullptr || prefix == nullptr)
            return false;

        while (*prefix != '\0')
        {
            char s = *symbol;
            char p = *prefix;
            if (s >= 'a' && s <= 'z')
                s = static_cast<char>(s - 'a' + 'A');
            if (p >= 'a' && p <= 'z')
                p = static_cast<char>(p - 'a' + 'A');
            if (s == '\0' || s != p)
                return false;
            ++symbol;
            ++prefix;
        }
        return true;
    }

    static const char* MappingNameForSymbol(const char* symbol)
    {
        if (SymbolStartsWith(symbol, "ES")
            || SymbolStartsWith(symbol, "MES"))
        {
            return MAPPING_NAME_ES;
        }
        return MAPPING_NAME;
    }

    static bool GetReferenceLast(SCStudyInterfaceRef& sc,
        const int chartNumber, double& outLast)
    {
        outLast = 0.0;
        if (chartNumber <= 0)
            return false;

        SCGraphData baseData;
        sc.GetChartBaseData(chartNumber, baseData);
        const int size = baseData[SC_LAST].GetArraySize();
        if (size <= 0)
            return false;

        outLast = baseData[SC_LAST][size - 1];
        return outLast > 0.0;
    }

    static void FormatLevelText(char* dest, const int destSize,
        const double refLevel)
    {
        if (IsMultiple(refLevel, 1.0))
            std::snprintf(dest, static_cast<size_t>(destSize), "%.0f",
                refLevel);
        else
            std::snprintf(dest, static_cast<size_t>(destSize), "%.1f",
                refLevel);
    }

    static void StyleForRefLevel(const double refLevel, int& kind,
        int& strength, int& colorRgb)
    {
        if (IsMultiple(refLevel, 5.0))
        {
            kind = 50;
            strength = 100;
            colorRgb = RGB(255, 170, 0);
        }
        else if (IsMultiple(refLevel, 2.5))
        {
            kind = 25;
            strength = 86;
            colorRgb = RGB(255, 210, 70);
        }
        else if (IsMultiple(refLevel, 1.0))
        {
            kind = 10;
            strength = 72;
            colorRgb = RGB(70, 205, 255);
        }
        else
        {
            kind = 5;
            strength = 55;
            colorRgb = RGB(190, 200, 210);
        }
    }

    static void AddLevel(std::vector<LevelLabel>& labels,
        const double refLevel, const double projectedPrice,
        const double futuresTickSize)
    {
        if (labels.size() >= SLOT_COUNT || refLevel <= 0.0
            || projectedPrice <= 0.0)
        {
            return;
        }

        LevelLabel label;
        label.Price = RoundToTick(projectedPrice, futuresTickSize);
        if (label.Price <= 0.0)
            return;

        StyleForRefLevel(refLevel, label.Kind, label.Strength,
            label.ColorRgb);
        FormatLevelText(label.Text, static_cast<int>(sizeof(label.Text)),
            refLevel);
        labels.push_back(label);
    }

    static bool EnsureMapping(State& state, const char* mappingName)
    {
        if (mappingName == nullptr || mappingName[0] == '\0')
            mappingName = MAPPING_NAME;

        if (state.Mapping != nullptr
            && std::strcmp(state.MappingName, mappingName) == 0)
            return true;

        if (state.Mapping != nullptr)
        {
            uint32_t seq = state.Mapping->Sequence + 1u;
            if ((seq & 1u) == 0)
                ++seq;
            state.Mapping->Sequence = seq;
            state.Mapping->Enabled = 0;
            state.Mapping->Count = 0;
            MemoryBarrier();
            state.Mapping->Sequence = seq + 1u;
            UnmapViewOfFile(state.Mapping);
            state.Mapping = nullptr;
        }
        if (state.MappingHandle != nullptr)
        {
            CloseHandle(state.MappingHandle);
            state.MappingHandle = nullptr;
        }

        state.MappingHandle = CreateFileMappingA(INVALID_HANDLE_VALUE,
            nullptr, PAGE_READWRITE, 0, sizeof(LevelsMapping), mappingName);
        if (state.MappingHandle == nullptr)
            return false;

        state.Mapping = static_cast<LevelsMapping*>(MapViewOfFile(
            state.MappingHandle, FILE_MAP_ALL_ACCESS, 0, 0,
            sizeof(LevelsMapping)));
        if (state.Mapping == nullptr)
        {
            CloseHandle(state.MappingHandle);
            state.MappingHandle = nullptr;
            return false;
        }

        std::memset(state.Mapping, 0, sizeof(LevelsMapping));
        state.Mapping->LayoutVersion = LAYOUT_VERSION;
        CopyAscii(state.MappingName, static_cast<int>(sizeof(state.MappingName)),
            mappingName);
        state.ActiveRatio = 0.0;
        state.LastRatioCheckMs = 0;
        return true;
    }

    static void PublishLevels(SCStudyInterfaceRef& sc, LevelsMapping& mapping,
        const std::vector<LevelLabel>& labels, const double tickSize)
    {
        uint32_t seq = mapping.Sequence + 1u;
        if ((seq & 1u) == 0)
            ++seq;
        mapping.Sequence = seq;
        MemoryBarrier();

        mapping.LayoutVersion = LAYOUT_VERSION;
        mapping.Enabled = 1;
        const int publishCount =
            static_cast<int>(labels.size()) < SLOT_COUNT
            ? static_cast<int>(labels.size()) : SLOT_COUNT;
        mapping.Count = static_cast<uint32_t>(publishCount);
        mapping.UpdateUnixMs = NowUnixMs();
        mapping.TickSize = tickSize;
        CopyAscii(mapping.Symbol, static_cast<int>(sizeof(mapping.Symbol)),
            sc.Symbol.GetChars());

        for (int i = 0; i < SLOT_COUNT; ++i)
            std::memset(&mapping.Slots[i], 0, sizeof(LevelSlot));

        for (int i = 0; i < publishCount; ++i)
        {
            mapping.Slots[i].Price = labels[i].Price;
            mapping.Slots[i].Kind = labels[i].Kind;
            mapping.Slots[i].Strength = labels[i].Strength;
            CopyAscii(mapping.Slots[i].Label,
                static_cast<int>(sizeof(mapping.Slots[i].Label)),
                labels[i].Text);
            mapping.Slots[i].ColorRgb = labels[i].ColorRgb;
        }

        MemoryBarrier();
        mapping.Sequence = seq + 1u;
    }

    static void DisableMapping(State* state)
    {
        if (state == nullptr || state->Mapping == nullptr)
            return;

        uint32_t seq = state->Mapping->Sequence + 1u;
        if ((seq & 1u) == 0)
            ++seq;
        state->Mapping->Sequence = seq;
        state->Mapping->Enabled = 0;
        state->Mapping->Count = 0;
        MemoryBarrier();
        state->Mapping->Sequence = seq + 1u;
    }

    static void CloseState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_STATE);
        State* state = static_cast<State*>(pointer);
        if (state == nullptr)
            return;

        DisableMapping(state);
        if (state->Mapping != nullptr)
        {
            UnmapViewOfFile(state->Mapping);
            state->Mapping = nullptr;
        }
        if (state->MappingHandle != nullptr)
        {
            CloseHandle(state->MappingHandle);
            state->MappingHandle = nullptr;
        }
        delete state;
        pointer = nullptr;
    }

    static State* GetState(SCStudyInterfaceRef sc)
    {
        void*& pointer = sc.GetPersistentPointer(PKEY_STATE);
        if (pointer == nullptr)
            pointer = new State();
        return static_cast<State*>(pointer);
    }
}

SCSFExport scsf_ChrisStudies_DOM_external_QQQRoundLevels(
    SCStudyInterfaceRef sc)
{
    using namespace ChrisDOMExternalEtfLevels;

    SCInputRef In_EtfChart = sc.Input[0];

    if (sc.SetDefaults)
    {
        sc.GraphName = "04_DOM_ETF";
        sc.StudyDescription =
            "LIVE shared-memory ETF round-level feed for DOM chart overlays. "
            "Use a QQQ or SPY reference chart number. No logs.";
        sc.AutoLoop = 0;
        sc.GraphRegion = 0;
        sc.ValueFormat = VALUEFORMAT_INHERITED;
        sc.UpdateAlways = 1;
        sc.ChartUpdateIntervalInMilliseconds = 500;
        sc.FreeDLL = 0;

        In_EtfChart.Name = "Reference ETF Chart Number (QQQ / SPY)";
        In_EtfChart.SetChartNumber(0);
        for (int i = 1; i < 64; ++i)
            sc.Input[i].Name = "";
        return;
    }

    if (sc.LastCallToFunction)
    {
        CloseState(sc);
        return;
    }

    State* state = GetState(sc);
    const char* mappingName = MappingNameForSymbol(sc.Symbol.GetChars());
    if (state == nullptr || !EnsureMapping(*state, mappingName))
        return;

    if (sc.ArraySize <= 0 || sc.TickSize <= 0.0f)
    {
        DisableMapping(state);
        return;
    }

    double etfLast = 0.0;
    if (!GetReferenceLast(sc, In_EtfChart.GetChartNumber(), etfLast))
    {
        DisableMapping(state);
        return;
    }

    const double futuresLast = sc.LastTradePrice > 0.0
        ? sc.LastTradePrice
        : static_cast<double>(sc.Close[sc.ArraySize - 1]);
    if (futuresLast <= 0.0 || etfLast <= 0.0)
    {
        DisableMapping(state);
        return;
    }

    const int64_t nowMs = NowUnixMs();
    const double rawRatio = futuresLast / etfLast;
    const bool timeDue = state->LastRatioCheckMs <= 0
        || nowMs < state->LastRatioCheckMs
        || nowMs >= state->LastRatioCheckMs + RATIO_UPDATE_MS;

    if (state->ActiveRatio <= 0.0)
    {
        state->ActiveRatio = rawRatio;
        state->LastRatioCheckMs = nowMs;
    }
    else if (timeDue)
    {
        const double projectedMove =
            std::fabs(rawRatio - state->ActiveRatio) * etfLast;
        if (projectedMove >= MIN_PROJECTED_MOVE_POINTS)
            state->ActiveRatio = rawRatio;
        state->LastRatioCheckMs = nowMs;
    }

    if (state->ActiveRatio <= 0.0)
    {
        DisableMapping(state);
        return;
    }

    const double firstRef = std::floor((etfLast
        - LEVELS_EACH_SIDE * LEVEL_STEP) / LEVEL_STEP) * LEVEL_STEP;

    std::vector<LevelLabel> labels;
    labels.reserve(SLOT_COUNT);
    for (int i = 0; i < LEVELS_EACH_SIDE * 2 + 1; ++i)
    {
        const double refLevel = RoundToStep(firstRef + i * LEVEL_STEP,
            LEVEL_STEP);
        const double projected = refLevel * state->ActiveRatio;
        AddLevel(labels, refLevel, projected,
            static_cast<double>(sc.TickSize));
    }

    PublishLevels(sc, *state->Mapping, labels,
        static_cast<double>(sc.TickSize));

    SCString graphName;
    graphName.Format("04_DOM_ETF (%s)", BUILD);
    sc.GraphName = graphName;
}

namespace ChrisDOMExternalScaleReceiver
{
    static constexpr const char* MAPPING_NAME =
        "Local\\ChrisStudies_DOM_Link_v2";
    static constexpr uint32_t LAYOUT_VERSION = 3;
    static constexpr uint32_t MODE_RANGE_AND_CENTER = 0;
    static constexpr uint32_t MODE_EXPLICIT_TOPBOTTOM = 1;

    enum PersistentSlots
    {
        PKEY_MAPPING_HANDLE = 40,
        PKEY_MAPPING_VIEW = 41,
        PKEY_LAST_COUNTER_LO = 42,
        PKEY_LAST_COUNTER_HI = 43,
        PKEY_LAST_OPEN_TRY_MS = 44
    };

    struct ScaleState
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t WriterPid;
        uint32_t Reserved0;
        uint32_t Mode;
        uint32_t Enabled;
        double PointRange;
        double CenterPrice;
        double TopPrice;
        double BottomPrice;
        double ScaleValueOffset;
        uint64_t UpdateCounter;
        int64_t LastUpdateUnixMicros;
        char SymbolFilter[64];
        double DomTopScreenY;
        double DomBottomScreenY;
        uint8_t Reserved1[240];
    };

    static_assert(sizeof(ScaleState) == 400,
        "DOM scale receiver layout must stay 400 bytes.");

    static void CloseMapping(SCStudyInterfaceRef sc)
    {
        void*& view = sc.GetPersistentPointer(PKEY_MAPPING_VIEW);
        if (view != nullptr)
        {
            UnmapViewOfFile(view);
            view = nullptr;
        }

        void*& handlePtr = sc.GetPersistentPointer(PKEY_MAPPING_HANDLE);
        if (handlePtr != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(handlePtr));
            handlePtr = nullptr;
        }
    }

    static const ScaleState* EnsureMapping(SCStudyInterfaceRef sc)
    {
        void*& view = sc.GetPersistentPointer(PKEY_MAPPING_VIEW);
        if (view != nullptr)
            return static_cast<const ScaleState*>(view);

        const int64_t nowMs = ChrisDOMExternal::NowUnixMs();
        const int64_t lastTryMs = sc.GetPersistentInt64(PKEY_LAST_OPEN_TRY_MS);
        if (nowMs >= lastTryMs && nowMs - lastTryMs < 250)
            return nullptr;
        sc.SetPersistentInt64(PKEY_LAST_OPEN_TRY_MS, nowMs);

        HANDLE handle = OpenFileMappingA(FILE_MAP_READ, FALSE, MAPPING_NAME);
        if (handle == nullptr)
            return nullptr;

        void* mappedView = MapViewOfFile(handle, FILE_MAP_READ, 0, 0,
            sizeof(ScaleState));
        if (mappedView == nullptr)
        {
            CloseHandle(handle);
            return nullptr;
        }

        const ScaleState* state = static_cast<const ScaleState*>(mappedView);
        if (state->LayoutVersion != LAYOUT_VERSION)
        {
            UnmapViewOfFile(mappedView);
            CloseHandle(handle);
            return nullptr;
        }

        sc.GetPersistentPointer(PKEY_MAPPING_HANDLE) = handle;
        view = mappedView;
        return state;
    }

    static bool TryReadStable(const ScaleState* source, ScaleState& output)
    {
        if (source == nullptr)
            return false;

        for (int attempt = 0; attempt < 8; ++attempt)
        {
            const uint32_t sequence1 = source->Sequence;
            if ((sequence1 & 1u) != 0)
                continue;

            std::memcpy(&output, source, sizeof(output));
            std::atomic_thread_fence(std::memory_order_acquire);

            const uint32_t sequence2 = source->Sequence;
            if (sequence1 == sequence2 && (sequence2 & 1u) == 0)
                return true;
        }

        return false;
    }

    static uint64_t LastCounter(SCStudyInterfaceRef sc)
    {
        return (static_cast<uint64_t>(static_cast<uint32_t>(
            sc.GetPersistentInt(PKEY_LAST_COUNTER_HI))) << 32)
            | static_cast<uint64_t>(static_cast<uint32_t>(
                sc.GetPersistentInt(PKEY_LAST_COUNTER_LO)));
    }

    static void SetLastCounter(SCStudyInterfaceRef sc, const uint64_t value)
    {
        sc.SetPersistentInt(PKEY_LAST_COUNTER_LO,
            static_cast<int>(static_cast<uint32_t>(value)));
        sc.SetPersistentInt(PKEY_LAST_COUNTER_HI,
            static_cast<int>(static_cast<uint32_t>(value >> 32)));
    }

    static void ApplyScale(SCStudyInterfaceRef sc, const ScaleState& snap)
    {
        if (snap.Enabled == 0)
            return;

        if (snap.Mode == MODE_RANGE_AND_CENTER && snap.PointRange > 0.0)
        {
            const float desiredRange =
                static_cast<float>(snap.PointRange);
            const float desiredOffset =
                static_cast<float>(snap.ScaleValueOffset);
            if (sc.BaseGraphScaleRangeType == SCALE_CONSTANT_RANGE
                && std::fabs(sc.BaseGraphScaleConstRange - desiredRange)
                    < 1e-6f
                && std::fabs(sc.BaseGraphScaleValueOffset - desiredOffset)
                    < 1e-6f)
            {
                return;
            }

            sc.BaseGraphScaleRangeType = SCALE_CONSTANT_RANGE;
            sc.BaseGraphScaleConstRange = desiredRange;
            sc.BaseGraphScaleValueOffset = desiredOffset;
            sc.ScaleRangeType = SCALE_CONSTANT_RANGE;
            return;
        }

        if (snap.Mode != MODE_EXPLICIT_TOPBOTTOM
            || snap.TopPrice <= snap.BottomPrice)
        {
            return;
        }

        double receiverTop = snap.TopPrice;
        double receiverBottom = snap.BottomPrice;
        if (snap.DomBottomScreenY > snap.DomTopScreenY + 10.0)
        {
            HWND chartWindow = sc.GetChartWindowHandle(sc.ChartNumber);
            int receiverRegionTop = sc.StudyRegionTopCoordinate;
            int receiverRegionBottom = sc.StudyRegionBottomCoordinate;
            if (receiverRegionBottom <= receiverRegionTop + 10)
            {
                receiverRegionTop = sc.ChartRegion1TopCoordinate;
                receiverRegionBottom = sc.ChartRegion1BottomCoordinate;
            }

            if (chartWindow != nullptr
                && receiverRegionBottom > receiverRegionTop + 10)
            {
                POINT regionTop = {};
                POINT regionBottom = {};
                regionTop.y = receiverRegionTop;
                regionBottom.y = receiverRegionBottom;
                if (ClientToScreen(chartWindow, &regionTop)
                    && ClientToScreen(chartWindow, &regionBottom))
                {
                    const double domRange = snap.TopPrice - snap.BottomPrice;
                    const double domPixelRange =
                        snap.DomBottomScreenY - snap.DomTopScreenY;
                    const double pointsPerScreenPixel =
                        domRange / domPixelRange;
                    receiverTop = snap.TopPrice
                        + (snap.DomTopScreenY
                            - static_cast<double>(regionTop.y))
                            * pointsPerScreenPixel;
                    receiverBottom = snap.TopPrice
                        + (snap.DomTopScreenY
                            - static_cast<double>(regionBottom.y))
                            * pointsPerScreenPixel;
                }
            }
        }

        const float desiredTop = static_cast<float>(receiverTop);
        const float desiredBottom = static_cast<float>(receiverBottom);
        if (sc.BaseGraphScaleRangeType == SCALE_USERDEFINED
            && std::fabs(sc.BaseGraphScaleRangeTop - desiredTop) < 1e-6f
            && std::fabs(sc.BaseGraphScaleRangeBottom - desiredBottom)
                < 1e-6f)
        {
            return;
        }

        sc.AutoScalePaddingPercentage = 0.0f;
        sc.BaseGraphAutoScalePaddingPercentage = 0.0f;
        sc.BaseGraphScaleRangeType = SCALE_USERDEFINED;
        sc.ScaleRangeType = SCALE_USERDEFINED;
        sc.ScaleRangeTop = desiredTop;
        sc.ScaleRangeBottom = desiredBottom;
        sc.BaseGraphScaleRangeTop = desiredTop;
        sc.BaseGraphScaleRangeBottom = desiredBottom;
    }
}

SCSFExport scsf_ChrisStudies_DOM_external_ReceiverScaling(
    SCStudyInterfaceRef sc)
{
    using namespace ChrisDOMExternalScaleReceiver;

    if (sc.SetDefaults)
    {
        sc.GraphName = "05_DOM_ReceiverScaling";
        sc.StudyDescription =
            "No-input receiver that makes this Sierra chart follow the CHRIS "
            "DOM vertical scale/range. Add it only to charts you want linked.";
        sc.GraphRegion = 0;
        sc.AutoLoop = 0;
        sc.UpdateAlways = 1;
        sc.HideStudy = 1;
        sc.FreeDLL = 0;
        for (int i = 0; i < 64; ++i)
            sc.Input[i].Name = "";
        return;
    }

    if (sc.LastCallToFunction)
    {
        CloseMapping(sc);
        return;
    }

    const ScaleState* state = EnsureMapping(sc);
    if (state == nullptr)
        return;

    ScaleState snapshot = {};
    if (!TryReadStable(state, snapshot))
        return;

    if (snapshot.LayoutVersion != LAYOUT_VERSION)
    {
        CloseMapping(sc);
        return;
    }

    ApplyScale(sc, snapshot);
    SetLastCounter(sc, snapshot.UpdateCounter);
}

// Embedded DOM book/tape/order bridge. Sierra remote build uploads only this
// source file, so keep DOMStats inlined instead of #include-ing another local
// .cpp that the build server cannot see.
#undef SCDLLName

// Keep the scalp-average publisher in this DOM External DLL so the live DOM
// setup has one obvious place to add every feed it needs.
#define SCDLLName(name)
#define scsf_Chris_Scalp_New_Avg_Price scsf_ChrisStudies_DOM_external_ScalpAvg
#define CHRIS_SCALP_DOM_EXTERNAL_GRAPH_NAME
// Inlined for Sierra remote build: build server only receives this one source file.
#include "sierrachart.h"
#include <vector>
#include <cmath>
#include <cstdlib>
#include <windows.h>
#include <cstdint>
#include <cstring>
#include <cstddef>

SCDLLName("ChrisStudies_Scalp_New_Avg_Price");

// ============================================================================
// ChrisStudies - Scalp New Avg Price
// Display-only average-improvement tracker.
//
// Important: this study does NOT trust Sierra Chart's AveragePrice for the
// math. It builds its own position model from order fills. Sierra position
// quantity is used only as a sync check.
// ============================================================================

#define CHRIS_SCALP_NEW_AVG_BUILD "v1.11.0_DOM_FEED"

namespace ScalpNewAvg
{
    enum Inputs
    {
        IN_ENABLED = 0,
        IN_POINT_VALUE_OVERRIDE,
        IN_CORE_CONTRACTS,
        IN_REBUILD_FROM_FILL_HISTORY_NOW,
        IN_CLEAR_START_NEXT_FILL_NOW,
        IN_RESET_ON_FLAT,
        IN_SHOW_SIERRA_AVG,
        IN_SHOW_CORE_AVG,
        IN_SHOW_EFFECTIVE_AVG,
        IN_SHOW_TARGET_LINES,
        IN_TARGET_1_DOLLARS,
        IN_TARGET_2_DOLLARS,
        IN_TARGET_3_DOLLARS,
        IN_TARGET_4_DOLLARS,
        IN_LINE_BARS_BACK,
        IN_LINE_FORWARD_BARS,
        IN_LABEL_OFFSET_BARS,
        IN_SIERRA_AVG_COLOR,
        IN_CORE_AVG_COLOR,
        IN_EFFECTIVE_AVG_COLOR,
        IN_TARGET_COLOR,
        IN_NEGATIVE_CREDIT_COLOR,
        IN_TEXT_COLOR,
        IN_LINE_WIDTH,
        IN_FONT_SIZE,
        IN_LOG_LEVEL,
        IN_WRITE_CSV_LOG,
        IN_CSV_LOG_FILE_NAME,
        IN_SHOW_BIG_READOUT,
        IN_BIG_READOUT_FONT_SIZE,
        IN_BIG_READOUT_X_PERCENT,
        IN_BIG_READOUT_Y_PERCENT,
        IN_BIG_READOUT_ADVERSE_COLOR,
        IN_BIG_READOUT_FAVORABLE_COLOR,
        IN_PROFIT_LINES
    };

    static const int PERSIST_SLOT_STATE = 1;
    static const int LINE_BASE = 9400000;
    static const int LINE_COUNT = 100;

    static constexpr const char* SCALP_AVG_MAPPING_NAME =
        "Local\\ChrisStudies_ScalpNewAvg_v1";
    static constexpr uint32_t SCALP_AVG_LAYOUT_VERSION = 1;
    static constexpr int SCALP_AVG_HEADER_SIZE = 256;
    static constexpr int SCALP_AVG_STEP_COUNT = 64;
    static constexpr int SCALP_AVG_STEP_SIZE = 64;
    static constexpr int SCALP_AVG_MAPPING_SIZE =
        SCALP_AVG_HEADER_SIZE + SCALP_AVG_STEP_COUNT * SCALP_AVG_STEP_SIZE;

    enum ScalpAvgFlags : uint32_t
    {
        SCALP_AVG_FLAG_ACTIVE_POSITION = 1u << 0,
        SCALP_AVG_FLAG_FALLBACK_UNVERIFIED = 1u << 1,
        SCALP_AVG_FLAG_SYNC_MISMATCH = 1u << 2,
        SCALP_AVG_FLAG_NEGATIVE_BANKED_CREDIT = 1u << 3,
        SCALP_AVG_FLAG_FLAT = 1u << 4
    };

    struct AvgStep
    {
        int64_t TimeUnixMs;
        double EffectiveAvgPrice;
        double GrossAvgPrice;
        double CoreAvgPrice;
        double BankedCreditCurrency;
        int SyntheticSignedQty;
        int CoreQty;
        int OpenScalpQty;
        unsigned int FillIndex;
        unsigned int Flags;

        AvgStep()
            : TimeUnixMs(0)
            , EffectiveAvgPrice(0.0)
            , GrossAvgPrice(0.0)
            , CoreAvgPrice(0.0)
            , BankedCreditCurrency(0.0)
            , SyntheticSignedQty(0)
            , CoreQty(0)
            , OpenScalpQty(0)
            , FillIndex(0)
            , Flags(0)
        {
        }
    };

#pragma pack(push, 1)
    struct ScalpAvgStepSlot
    {
        int64_t TimeUnixMs;
        double EffectiveAvgPrice;
        double GrossAvgPrice;
        double CoreAvgPrice;
        double BankedCreditCurrency;
        int32_t SyntheticSignedQty;
        int32_t CoreQty;
        int32_t OpenScalpQty;
        uint32_t FillIndex;
        uint32_t Flags;
        uint32_t Reserved;
    };

    struct ScalpAvgSharedSnapshot
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t Flags;
        uint64_t UpdateCounter;
        int64_t LastUpdateUnixMs;
        char Symbol[32];
        char TradeAccount[32];
        double TickSize;
        double PointValue;
        double SierraAvgPrice;
        double CoreAvgPrice;
        double GrossAvgPrice;
        double EffectiveAvgPrice;
        double BankedCreditCurrency;
        double CurrentPrice;
        int32_t SyntheticSignedQty;
        int32_t SierraSignedQty;
        int32_t CoreQty;
        int32_t OpenScalpQty;
        uint32_t FillCount;
        uint32_t ProcessedFillCount;
        uint32_t StepCount;
        uint32_t LatestStepSequence;
        double FallbackAvgPrice;
        uint8_t Reserved[56];
        ScalpAvgStepSlot Steps[SCALP_AVG_STEP_COUNT];
    };
#pragma pack(pop)

    static_assert(sizeof(ScalpAvgStepSlot) == SCALP_AVG_STEP_SIZE,
        "Scalp avg step slot must stay 64 bytes.");
    static_assert(offsetof(ScalpAvgSharedSnapshot, Steps)
        == SCALP_AVG_HEADER_SIZE,
        "Scalp avg header must stay 256 bytes.");
    static_assert(sizeof(ScalpAvgSharedSnapshot) == SCALP_AVG_MAPPING_SIZE,
        "Scalp avg mapping size mismatch.");

    struct ScalpLot
    {
        int Qty;
        double EntryPrice;

        ScalpLot()
            : Qty(0)
            , EntryPrice(0.0)
        {
        }
    };

    struct State
    {
        int SyntheticSignedQty;
        int CoreQty;
        double CoreAvgPrice;
        double BankedCreditCurrency;
        std::vector<ScalpLot> ScalpLots;
        int ProcessedFillCount;
        int FillCursorInitialized;
        int StartupLogged;
        int LastSierraSignedQty;
        int FallbackActive;
        double FallbackAvgPrice;
        SCString LastFlatSummary;
        std::vector<AvgStep> AvgSteps;
        unsigned int LatestStepSequence;
        uint64_t PublishCounter;
        HANDLE ScalpAvgMappingHandle;
        ScalpAvgSharedSnapshot* ScalpAvgView;

        State()
            : SyntheticSignedQty(0)
            , CoreQty(0)
            , CoreAvgPrice(0.0)
            , BankedCreditCurrency(0.0)
            , ScalpLots()
            , ProcessedFillCount(0)
            , FillCursorInitialized(0)
            , StartupLogged(0)
            , LastSierraSignedQty(0)
            , FallbackActive(0)
            , FallbackAvgPrice(0.0)
            , LastFlatSummary()
            , AvgSteps()
            , LatestStepSequence(0)
            , PublishCounter(0)
            , ScalpAvgMappingHandle(NULL)
            , ScalpAvgView(NULL)
        {
        }
    };

    static int AbsInt(int value)
    {
        return value < 0 ? -value : value;
    }

    static int SignFromQty(int signedQty)
    {
        if (signedQty > 0)
            return 1;
        if (signedQty < 0)
            return -1;
        return 0;
    }

    static int RoundedPositionQty(double qty)
    {
        if (qty > 0.0)
            return (int)std::floor(qty + 0.5);
        if (qty < 0.0)
            return -(int)std::floor(-qty + 0.5);
        return 0;
    }

    static const char* SideText(int side)
    {
        if (side > 0)
            return "LONG";
        if (side < 0)
            return "SHORT";
        return "FLAT";
    }

    static const char* FillSideText(BuySellEnum side)
    {
        if (side == BSE_BUY)
            return "BUY";
        if (side == BSE_SELL)
            return "SELL";
        return "UNKNOWN";
    }

    static char UpperAscii(char c)
    {
        if (c >= 'a' && c <= 'z')
            return (char)(c - ('a' - 'A'));
        return c;
    }

    static bool SymbolStartsWithNoCase(const SCString& symbol,
        const char* prefix)
    {
        if (prefix == NULL)
            return false;

        const char* text = symbol.GetChars();
        if (text == NULL)
            return false;

        while (*prefix != 0)
        {
            if (*text == 0)
                return false;
            if (UpperAscii(*text) != UpperAscii(*prefix))
                return false;
            ++text;
            ++prefix;
        }

        return true;
    }

    static double KnownFuturesPointValue(const SCString& symbol)
    {
        if (SymbolStartsWithNoCase(symbol, "MNQ"))
            return 2.0;
        if (SymbolStartsWithNoCase(symbol, "NQ"))
            return 20.0;
        if (SymbolStartsWithNoCase(symbol, "MES"))
            return 5.0;
        if (SymbolStartsWithNoCase(symbol, "ES"))
            return 50.0;
        if (SymbolStartsWithNoCase(symbol, "MYM"))
            return 0.5;
        if (SymbolStartsWithNoCase(symbol, "YM"))
            return 5.0;
        if (SymbolStartsWithNoCase(symbol, "M2K"))
            return 5.0;
        if (SymbolStartsWithNoCase(symbol, "RTY"))
            return 50.0;
        return 0.0;
    }

    static double RoundToTick(SCStudyInterfaceRef sc, double price)
    {
        if (sc.TickSize <= 0.0f)
            return price;
        return (double)sc.RoundToTickSize(price);
    }

    static double PointValue(SCStudyInterfaceRef sc, double overrideValue)
    {
        if (overrideValue > 0.0)
            return overrideValue;

        const SCString tradeSymbol = sc.GetTradeSymbol();
        if (!tradeSymbol.IsEmpty())
        {
            const double knownPointValue = KnownFuturesPointValue(tradeSymbol);
            if (knownPointValue > 0.0)
                return knownPointValue;

            const double tradeTickSize =
                sc.GetSymbolDataValue(SYMBOL_DATA_TICK_SIZE, tradeSymbol);
            const double tradeCurrencyValuePerTick =
                sc.GetSymbolDataValue(SYMBOL_DATA_CURRENCY_VALUE_PER_TICK,
                    tradeSymbol);
            if (tradeTickSize > 0.0 && tradeCurrencyValuePerTick > 0.0)
                return tradeCurrencyValuePerTick / tradeTickSize;
        }

        if (sc.TickSize > 0.0f && sc.CurrencyValuePerTick > 0.0f)
            return (double)sc.CurrencyValuePerTick / (double)sc.TickSize;

        // Last-resort fallback keeps the study visible on symbols/accounts
        // where Sierra has not populated CurrencyValuePerTick. MNQ is $2/pt.
        // Override this input for NQ ($20/pt), ES ($50/pt), MES ($5/pt), etc.
        return 2.0;
    }

    static int OpenScalpQty(const State* state)
    {
        int qty = 0;
        if (state == NULL)
            return qty;
        for (size_t i = 0; i < state->ScalpLots.size(); ++i)
            qty += state->ScalpLots[i].Qty;
        return qty;
    }

    static double GrossSyntheticAverage(const State* state)
    {
        if (state == NULL)
            return 0.0;

        const int totalQty = AbsInt(state->SyntheticSignedQty);
        if (totalQty <= 0)
            return 0.0;

        double totalCost = (double)state->CoreQty * state->CoreAvgPrice;
        for (size_t i = 0; i < state->ScalpLots.size(); ++i)
            totalCost += (double)state->ScalpLots[i].Qty
                * state->ScalpLots[i].EntryPrice;

        return totalCost / (double)totalQty;
    }

    static double EffectiveAveragePrice(const State* state, double pointValue)
    {
        if (state == NULL)
            return 0.0;

        const int side = SignFromQty(state->SyntheticSignedQty);
        const int totalQty = AbsInt(state->SyntheticSignedQty);
        if (side == 0 || totalQty <= 0)
            return 0.0;

        const double grossAvg = GrossSyntheticAverage(state);
        if (pointValue <= 0.0)
            return grossAvg;

        const double creditPoints =
            state->BankedCreditCurrency / ((double)totalQty * pointValue);
        return side > 0 ? grossAvg - creditPoints : grossAvg + creditPoints;
    }

    static int64_t NowUnixMs()
    {
        FILETIME fileTime;
        GetSystemTimeAsFileTime(&fileTime);
        ULARGE_INTEGER value;
        value.LowPart = fileTime.dwLowDateTime;
        value.HighPart = fileTime.dwHighDateTime;
        return (int64_t)((value.QuadPart - 116444736000000000ULL)
            / 10000ULL);
    }

    static void CloseScalpAvgPublisher(State* state)
    {
        if (state == NULL)
            return;
        if (state->ScalpAvgView != NULL)
        {
            UnmapViewOfFile(state->ScalpAvgView);
            state->ScalpAvgView = NULL;
        }
        if (state->ScalpAvgMappingHandle != NULL)
        {
            CloseHandle(state->ScalpAvgMappingHandle);
            state->ScalpAvgMappingHandle = NULL;
        }
    }

    static bool EnsureScalpAvgPublisher(State* state)
    {
        if (state == NULL)
            return false;
        if (state->ScalpAvgView != NULL)
            return true;

        state->ScalpAvgMappingHandle = CreateFileMappingA(
            INVALID_HANDLE_VALUE, NULL, PAGE_READWRITE, 0,
            SCALP_AVG_MAPPING_SIZE, SCALP_AVG_MAPPING_NAME);
        if (state->ScalpAvgMappingHandle == NULL)
            return false;

        void* view = MapViewOfFile(state->ScalpAvgMappingHandle,
            FILE_MAP_ALL_ACCESS, 0, 0, SCALP_AVG_MAPPING_SIZE);
        if (view == NULL)
        {
            CloseHandle(state->ScalpAvgMappingHandle);
            state->ScalpAvgMappingHandle = NULL;
            return false;
        }

        state->ScalpAvgView = (ScalpAvgSharedSnapshot*)view;
        std::memset(state->ScalpAvgView, 0, SCALP_AVG_MAPPING_SIZE);
        state->ScalpAvgView->LayoutVersion = SCALP_AVG_LAYOUT_VERSION;
        return true;
    }

    static void CopyFixed(char* destination, size_t capacity,
        const char* source)
    {
        if (destination == NULL || capacity == 0)
            return;
        std::memset(destination, 0, capacity);
        if (source == NULL)
            return;
        std::strncpy(destination, source, capacity - 1);
    }

    static uint32_t ScalpAvgFlagsFor(const State* state, int sierraSignedQty)
    {
        uint32_t flags = 0;
        if (state == NULL || state->SyntheticSignedQty == 0)
            flags |= SCALP_AVG_FLAG_FLAT;
        else
            flags |= SCALP_AVG_FLAG_ACTIVE_POSITION;
        if (state != NULL && state->FallbackActive != 0)
            flags |= SCALP_AVG_FLAG_FALLBACK_UNVERIFIED;
        if (state != NULL && state->SyntheticSignedQty != sierraSignedQty)
            flags |= SCALP_AVG_FLAG_SYNC_MISMATCH;
        if (state != NULL && state->BankedCreditCurrency < 0.0)
            flags |= SCALP_AVG_FLAG_NEGATIVE_BANKED_CREDIT;
        return flags;
    }

    static void DisableScalpAvgPublisher(State* state)
    {
        if (state == NULL || !EnsureScalpAvgPublisher(state))
            return;
        ScalpAvgSharedSnapshot* view = state->ScalpAvgView;
        uint32_t seq = view->Sequence + 1u;
        if ((seq & 1u) == 0)
            ++seq;
        view->Sequence = seq;
        MemoryBarrier();
        view->Enabled = 0;
        view->Flags = SCALP_AVG_FLAG_FLAT;
        view->LastUpdateUnixMs = NowUnixMs();
        MemoryBarrier();
        view->Sequence = seq + 1u;
    }

    static void AppendScalpAvgStepIfChanged(SCStudyInterfaceRef sc,
        State* state, double pointValue, int fillIndex, int sierraSignedQty,
        uint32_t extraFlags = 0)
    {
        if (state == NULL || state->SyntheticSignedQty == 0)
            return;

        const double effectiveAvg = EffectiveAveragePrice(state, pointValue);
        if (effectiveAvg <= 0.0)
            return;

        AvgStep step;
        step.TimeUnixMs = NowUnixMs();
        step.EffectiveAvgPrice = RoundToTick(sc, effectiveAvg);
        step.GrossAvgPrice = RoundToTick(sc, GrossSyntheticAverage(state));
        step.CoreAvgPrice = RoundToTick(sc, state->CoreAvgPrice);
        step.BankedCreditCurrency = state->BankedCreditCurrency;
        step.SyntheticSignedQty = state->SyntheticSignedQty;
        step.CoreQty = state->CoreQty;
        step.OpenScalpQty = OpenScalpQty(state);
        step.FillIndex = fillIndex >= 0 ? (unsigned int)fillIndex : 0u;
        step.Flags = ScalpAvgFlagsFor(state, sierraSignedQty) | extraFlags;

        const double threshold = sc.TickSize > 0.0f
            ? (double)sc.TickSize * 0.01 : 0.000001;
        if (!state->AvgSteps.empty())
        {
            const AvgStep& last = state->AvgSteps.back();
            if (std::fabs(last.EffectiveAvgPrice - step.EffectiveAvgPrice)
                    <= threshold
                && std::fabs(last.GrossAvgPrice - step.GrossAvgPrice)
                    <= threshold
                && std::fabs(last.BankedCreditCurrency
                    - step.BankedCreditCurrency) <= 0.01
                && last.SyntheticSignedQty == step.SyntheticSignedQty
                && last.CoreQty == step.CoreQty
                && last.OpenScalpQty == step.OpenScalpQty
                && last.Flags == step.Flags)
            {
                return;
            }
        }

        state->AvgSteps.push_back(step);
        if (state->AvgSteps.size() > SCALP_AVG_STEP_COUNT)
            state->AvgSteps.erase(state->AvgSteps.begin(),
                state->AvgSteps.begin()
                    + (state->AvgSteps.size() - SCALP_AVG_STEP_COUNT));
        ++state->LatestStepSequence;
    }

    static void PublishScalpAvgSnapshot(SCStudyInterfaceRef sc, State* state,
        const s_SCPositionData& position, double pointValue)
    {
        if (state == NULL || !EnsureScalpAvgPublisher(state))
            return;

        const int sierraSignedQty =
            RoundedPositionQty(position.PositionQuantity);
        const uint32_t flags = ScalpAvgFlagsFor(state, sierraSignedQty);
        ScalpAvgSharedSnapshot* view = state->ScalpAvgView;
        uint32_t seq = view->Sequence + 1u;
        if ((seq & 1u) == 0)
            ++seq;
        view->Sequence = seq;
        MemoryBarrier();

        view->LayoutVersion = SCALP_AVG_LAYOUT_VERSION;
        view->Enabled = 1;
        view->Flags = flags;
        view->UpdateCounter = ++state->PublishCounter;
        view->LastUpdateUnixMs = NowUnixMs();
        const SCString tradeSymbol = sc.GetTradeSymbol();
        CopyFixed(view->Symbol, sizeof(view->Symbol),
            !tradeSymbol.IsEmpty()
                ? tradeSymbol.GetChars()
                : sc.Symbol.GetChars());
        CopyFixed(view->TradeAccount, sizeof(view->TradeAccount),
            sc.SelectedTradeAccount.GetChars());
        view->TickSize = sc.TickSize;
        view->PointValue = pointValue;
        view->SierraAvgPrice = RoundToTick(sc, position.AveragePrice);
        view->CoreAvgPrice = RoundToTick(sc, state->CoreAvgPrice);
        view->GrossAvgPrice = RoundToTick(sc, GrossSyntheticAverage(state));
        view->EffectiveAvgPrice =
            RoundToTick(sc, EffectiveAveragePrice(state, pointValue));
        view->BankedCreditCurrency = state->BankedCreditCurrency;
        view->CurrentPrice = RoundToTick(sc, (double)sc.LastTradePrice);
        view->SyntheticSignedQty = state->SyntheticSignedQty;
        view->SierraSignedQty = sierraSignedQty;
        view->CoreQty = state->CoreQty;
        view->OpenScalpQty = OpenScalpQty(state);
        view->FillCount = (uint32_t)max(0, sc.GetOrderFillArraySize());
        view->ProcessedFillCount = (uint32_t)max(0,
            state->ProcessedFillCount);
        view->StepCount = (uint32_t)min((int)state->AvgSteps.size(),
            SCALP_AVG_STEP_COUNT);
        view->LatestStepSequence = state->LatestStepSequence;
        view->FallbackAvgPrice = RoundToTick(sc, state->FallbackAvgPrice);

        std::memset(view->Reserved, 0, sizeof(view->Reserved));
        std::memset(view->Steps, 0, sizeof(view->Steps));
        const int stepCount = (int)view->StepCount;
        const int firstStep = (int)state->AvgSteps.size() - stepCount;
        for (int i = 0; i < stepCount; ++i)
        {
            const AvgStep& source = state->AvgSteps[firstStep + i];
            ScalpAvgStepSlot& slot = view->Steps[i];
            slot.TimeUnixMs = source.TimeUnixMs;
            slot.EffectiveAvgPrice = source.EffectiveAvgPrice;
            slot.GrossAvgPrice = source.GrossAvgPrice;
            slot.CoreAvgPrice = source.CoreAvgPrice;
            slot.BankedCreditCurrency = source.BankedCreditCurrency;
            slot.SyntheticSignedQty = source.SyntheticSignedQty;
            slot.CoreQty = source.CoreQty;
            slot.OpenScalpQty = source.OpenScalpQty;
            slot.FillIndex = source.FillIndex;
            slot.Flags = source.Flags;
            slot.Reserved = 0;
        }

        MemoryBarrier();
        view->Sequence = seq + 1u;
    }

    static double TargetPriceForDollars(int side, double effectiveAvg,
        int absQty, double targetDollars, double pointValue)
    {
        if (side == 0 || absQty <= 0 || pointValue <= 0.0)
            return effectiveAvg;

        const double targetPoints = targetDollars
            / ((double)absQty * pointValue);
        return side > 0 ? effectiveAvg + targetPoints
            : effectiveAvg - targetPoints;
    }

    static void ParseProfitLines(const char* text,
        const double fallbackTargets[4], std::vector<double>& targets)
    {
        targets.clear();

        const char* cursor = text;
        while (cursor != NULL && *cursor != 0
            && targets.size() < 12)
        {
            char* endPtr = NULL;
            const double value = std::strtod(cursor, &endPtr);
            if (endPtr == cursor)
            {
                ++cursor;
                continue;
            }

            if (value > 0.0)
                targets.push_back(value);
            cursor = endPtr;
        }

        if (!targets.empty())
            return;

        for (int i = 0; i < 4; ++i)
        {
            if (fallbackTargets[i] > 0.0)
                targets.push_back(fallbackTargets[i]);
        }
    }

    static double ScalpPoints(int side, double entryPrice, double exitPrice)
    {
        return side > 0 ? (exitPrice - entryPrice) : (entryPrice - exitPrice);
    }

    static double PointsVsAverage(int side, double currentPrice,
        double effectiveAvg)
    {
        if (side > 0)
            return currentPrice - effectiveAvg;
        if (side < 0)
            return effectiveAvg - currentPrice;
        return 0.0;
    }

    static SCString CsvAuditPath(SCStudyInterfaceRef sc)
    {
        SCString fileName = sc.Input[IN_CSV_LOG_FILE_NAME].GetString();
        if (fileName.IsEmpty())
        {
            fileName.Format("ScalpNewAvg_chart%d_instance%d.csv",
                sc.ChartNumber, sc.StudyGraphInstanceID);
        }

        SCString path = sc.DataFilesFolder();
        if (!path.IsEmpty())
        {
            const int len = path.GetLength();
            const char last = path.GetChars()[len - 1];
            if (last != '\\' && last != '/')
                path += "\\";
        }
        path += fileName;
        return path;
    }

    static void AppendCsvLine(SCStudyInterfaceRef sc, const SCString& line)
    {
        if (sc.Input[IN_WRITE_CSV_LOG].GetYesNo() == 0)
            return;

        const SCString path = CsvAuditPath(sc);
        int fileHandle = 0;
        int openResult = sc.OpenFile(path, n_ACSIL::FILE_MODE_OPEN_TO_APPEND,
            fileHandle);
        if (openResult == 0)
            openResult = sc.OpenFile(path,
                n_ACSIL::FILE_MODE_CREATE_AND_OPEN_FOR_READ_WRITE,
                fileHandle);
        if (openResult == 0)
            return;

        SCString output = line;
        output += "\r\n";
        unsigned int bytesWritten = 0;
        sc.WriteFile(fileHandle, output.GetChars(),
            output.GetLength(), &bytesWritten);
        sc.CloseFile(fileHandle);
    }

    static void AppendAudit(SCStudyInterfaceRef sc, const State* state,
        int sierraSignedQty, double pointValue, const char* eventName,
        const SCString& note)
    {
        if (sc.Input[IN_WRITE_CSV_LOG].GetYesNo() == 0)
            return;

        const int side = state != NULL
            ? SignFromQty(state->SyntheticSignedQty) : 0;
        const double grossAvg = state != NULL
            ? GrossSyntheticAverage(state) : 0.0;
        const double effectiveAvg = state != NULL
            ? EffectiveAveragePrice(state, pointValue) : 0.0;

        SCString line;
        line.Format("%s,%s,%s,%d,%d,%s,%s,%d,%d,%d,%d,%.4f,%.4f,%.4f,%.2f,%.4f,%s",
            sc.FormatDateTime(sc.CurrentSystemDateTime).GetChars(),
            CHRIS_SCALP_NEW_AVG_BUILD,
            eventName != NULL ? eventName : "EVENT",
            sc.ChartNumber,
            sc.StudyGraphInstanceID,
            sc.Symbol.GetChars(),
            SideText(side),
            sierraSignedQty,
            state != NULL ? state->SyntheticSignedQty : 0,
            state != NULL ? state->CoreQty : 0,
            state != NULL ? OpenScalpQty(state) : 0,
            state != NULL ? state->CoreAvgPrice : 0.0,
            grossAvg,
            effectiveAvg,
            state != NULL ? state->BankedCreditCurrency : 0.0,
            pointValue,
            note.GetChars());
        AppendCsvLine(sc, line);
    }

    static void AppendAuditHeader(SCStudyInterfaceRef sc)
    {
        if (sc.Input[IN_WRITE_CSV_LOG].GetYesNo() == 0)
            return;

        SCString header;
        header.Format("time,build,event,chart,instance,symbol,side,sierraQty,synthQty,coreQty,scalpQty,coreAvg,grossAvg,newAvg,bankedCredit,pointValue,note");
        AppendCsvLine(sc, header);
    }

    static void ClearPositionMath(State* state)
    {
        if (state == NULL)
            return;
        state->SyntheticSignedQty = 0;
        state->CoreQty = 0;
        state->CoreAvgPrice = 0.0;
        state->BankedCreditCurrency = 0.0;
        state->ScalpLots.clear();
        state->FallbackActive = 0;
        state->FallbackAvgPrice = 0.0;
        state->AvgSteps.clear();
    }

    static double PositionFallbackAverage(SCStudyInterfaceRef sc,
        const s_SCPositionData& position)
    {
        double avg = RoundToTick(sc, position.AveragePrice);
        if (avg <= 0.0 && sc.LastTradePrice > 0.0f)
            avg = RoundToTick(sc, (double)sc.LastTradePrice);
        return avg;
    }

    static void ActivatePositionFallback(SCStudyInterfaceRef sc,
        State* state, const s_SCPositionData& position, int sierraSignedQty,
        double pointValue, int fillCount, int logLevel, const char* reason)
    {
        if (state == NULL || sierraSignedQty == 0)
            return;

        const double fallbackAvg = PositionFallbackAverage(sc, position);
        if (fallbackAvg <= 0.0)
            return;

        const double oldAvg = state->FallbackAvgPrice;
        const int oldQty = state->SyntheticSignedQty;
        const int wasFallback = state->FallbackActive;

        ClearPositionMath(state);
        state->FallbackActive = 1;
        state->FallbackAvgPrice = fallbackAvg;
        state->SyntheticSignedQty = sierraSignedQty;
        state->CoreQty = AbsInt(sierraSignedQty);
        state->CoreAvgPrice = fallbackAvg;
        state->BankedCreditCurrency = 0.0;
        state->ScalpLots.clear();

        const double diff = std::fabs(oldAvg - fallbackAvg);
        const double threshold = sc.TickSize > 0.0f
            ? (double)sc.TickSize * 0.5 : 0.0000001;
        const bool changed = wasFallback == 0 || oldQty != sierraSignedQty
            || diff > threshold;

        if (changed && logLevel >= 1)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] %s currentFillCount=%d currentSierraQty=%d fallbackAvg=%.4f. Drawing UNVERIFIED avg line immediately from live position.",
                CHRIS_SCALP_NEW_AVG_BUILD,
                reason != NULL ? reason : "LIVE_POSITION_FALLBACK",
                fillCount, sierraSignedQty, fallbackAvg);
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, sierraSignedQty, pointValue,
                reason != NULL ? reason : "LIVE_POSITION_FALLBACK", msg);
            state->LastFlatSummary = msg;
        }

        if (changed)
        {
            AppendScalpAvgStepIfChanged(sc, state, pointValue, fillCount,
                sierraSignedQty, SCALP_AVG_FLAG_FALLBACK_UNVERIFIED);
        }
    }

    static bool NeedsLivePositionFallbackSync(SCStudyInterfaceRef sc,
        const State* state, const s_SCPositionData& position,
        int sierraSignedQty)
    {
        if (state == NULL || sierraSignedQty == 0)
            return false;

        if (state->SyntheticSignedQty == 0)
            return true;

        if (state->FallbackActive == 0)
            return false;

        if (state->SyntheticSignedQty != sierraSignedQty)
            return true;

        if (state->BankedCreditCurrency != 0.0 || OpenScalpQty(state) != 0)
            return false;

        const double fallbackAvg = PositionFallbackAverage(sc, position);
        const double diff = std::fabs(state->FallbackAvgPrice - fallbackAvg);
        const double threshold = sc.TickSize > 0.0f
            ? (double)sc.TickSize * 0.5 : 0.0000001;
        return fallbackAvg > 0.0 && diff > threshold;
    }

    static void ResetEverything(State* state)
    {
        if (state == NULL)
            return;
        ClearPositionMath(state);
        state->ProcessedFillCount = 0;
        state->FillCursorInitialized = 0;
        state->LastSierraSignedQty = 0;
        state->LastFlatSummary = "";
    }

    static void DeleteDrawings(SCStudyInterfaceRef sc)
    {
        for (int i = 0; i < LINE_COUNT; ++i)
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + i);
    }

    static bool FillMatchesChartAndAccount(const s_SCOrderFillData& fill,
        const s_SCPositionData& position, SCStudyInterfaceRef sc)
    {
        (void)sc;
        // Some services use a different fill-symbol string than the chart
        // symbol. Account is a safer filter; symbol mismatches are logged
        // in the raw fill line instead of rejecting the fill.
        if (!position.TradeAccount.IsEmpty()
            && !fill.TradeAccount.IsEmpty()
            && fill.TradeAccount != position.TradeAccount)
        {
            return false;
        }
        return true;
    }

    static bool GetSignedFillQtyAndPrice(SCStudyInterfaceRef sc,
        const s_SCOrderFillData& fill, int& signedFillQty,
        double& fillPrice)
    {
        signedFillQty = 0;
        fillPrice = 0.0;

        const int fillQty = RoundedPositionQty(fill.Quantity);
        if (fillQty <= 0 || fill.FillPrice <= 0.0)
            return false;

        if (fill.BuySell == BSE_BUY)
            signedFillQty = fillQty;
        else if (fill.BuySell == BSE_SELL)
            signedFillQty = -fillQty;
        else
            return false;

        fillPrice = RoundToTick(sc, fill.FillPrice);
        return signedFillQty != 0 && fillPrice > 0.0;
    }

    static int FindOpenPositionStartFill(SCStudyInterfaceRef sc,
        const s_SCPositionData& position, int sierraSignedQty,
        int fillCount)
    {
        if (sierraSignedQty == 0 || fillCount <= 0)
            return -1;

        int runningSignedQty = 0;
        for (int i = fillCount - 1; i >= 0; --i)
        {
            s_SCOrderFillData fill;
            fill.Clear();
            sc.GetOrderFillEntry((unsigned int)i, fill);

            if (!FillMatchesChartAndAccount(fill, position, sc))
                continue;

            int signedFillQty = 0;
            double fillPrice = 0.0;
            if (!GetSignedFillQtyAndPrice(sc, fill, signedFillQty,
                fillPrice))
            {
                continue;
            }

            runningSignedQty += signedFillQty;
            if (runningSignedQty == sierraSignedQty)
                return i;
        }

        return -1;
    }

    static void LogStateSummary(SCStudyInterfaceRef sc, const State* state,
        int sierraSignedQty, double pointValue, int logLevel,
        const char* prefix)
    {
        if (state == NULL || logLevel < 2)
            return;

        const int side = SignFromQty(state->SyntheticSignedQty);
        const double grossAvg = GrossSyntheticAverage(state);
        const double effectiveAvg = EffectiveAveragePrice(state, pointValue);

        SCString msg;
        msg.Format("[ScalpNewAvg %s] %s side=%s synthQty=%d sierraQty=%d coreQty=%d scalpQty=%d coreAvg=%.4f grossAvg=%.4f newAvg=%.4f banked=%.2f pointValue=%.4f%s",
            CHRIS_SCALP_NEW_AVG_BUILD,
            prefix != NULL ? prefix : "SUMMARY",
            SideText(side),
            state->SyntheticSignedQty,
            sierraSignedQty,
            state->CoreQty,
            OpenScalpQty(state),
            state->CoreAvgPrice,
            grossAvg,
            effectiveAvg,
            state->BankedCreditCurrency,
            pointValue,
            state->SyntheticSignedQty != sierraSignedQty
                ? " SYNC_MISMATCH" : "");
        sc.AddMessageToLog(msg, 0);
        AppendAudit(sc, state, sierraSignedQty, pointValue,
            prefix != NULL ? prefix : "SUMMARY", msg);
    }

    static void AddCoreQty(SCStudyInterfaceRef sc, State* state, int side,
        int qty, double price, int fillIndex, double pointValue,
        int logLevel)
    {
        if (state == NULL || qty <= 0)
            return;

        const double totalCost =
            state->CoreAvgPrice * (double)state->CoreQty
            + price * (double)qty;
        state->CoreQty += qty;
        state->CoreAvgPrice = state->CoreQty > 0
            ? totalCost / (double)state->CoreQty : 0.0;
        state->SyntheticSignedQty += side * qty;

        if (logLevel >= 2)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] CORE_ADD fillIndex=%d side=%s qty=%d price=%.4f coreQty=%d coreAvg=%.4f",
                CHRIS_SCALP_NEW_AVG_BUILD, fillIndex, SideText(side),
                qty, price, state->CoreQty, state->CoreAvgPrice);
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, state->LastSierraSignedQty, pointValue,
                "CORE_ADD", msg);
        }
    }

    static void AddScalpQty(SCStudyInterfaceRef sc, State* state, int side,
        int qty, double price, int fillIndex, double pointValue,
        int logLevel)
    {
        if (state == NULL || qty <= 0)
            return;

        ScalpLot lot;
        lot.Qty = qty;
        lot.EntryPrice = price;
        state->ScalpLots.push_back(lot);
        state->SyntheticSignedQty += side * qty;

        if (logLevel >= 2)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] SCALP_ADD fillIndex=%d side=%s qty=%d price=%.4f openScalpQty=%d",
                CHRIS_SCALP_NEW_AVG_BUILD, fillIndex, SideText(side),
                qty, price, OpenScalpQty(state));
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, state->LastSierraSignedQty, pointValue,
                "SCALP_ADD", msg);
        }
    }

    static void CaptureFlatSummary(State* state, double pointValue)
    {
        if (state == NULL)
            return;

        SCString summary;
        summary.Format("Last flat: banked=$%.0f coreAvg=%.2f point=$%.2f",
            state->BankedCreditCurrency, state->CoreAvgPrice, pointValue);
        state->LastFlatSummary = summary;
    }

    static void CloseAgainstPosition(SCStudyInterfaceRef sc, State* state,
        int qtyToClose, double exitPrice, double pointValue, int fillIndex,
        int logLevel)
    {
        if (state == NULL || qtyToClose <= 0)
            return;

        const int side = SignFromQty(state->SyntheticSignedQty);
        int remaining = qtyToClose;
        double realizedCurrency = 0.0;

        while (remaining > 0 && !state->ScalpLots.empty())
        {
            ScalpLot& lot = state->ScalpLots.back();
            const int closedQty = lot.Qty < remaining ? lot.Qty : remaining;
            const double points = ScalpPoints(side, lot.EntryPrice, exitPrice);
            const double currency = points * (double)closedQty * pointValue;
            realizedCurrency += currency;

            if (logLevel >= 2)
            {
                SCString msg;
                msg.Format("[ScalpNewAvg %s] SCALP_CLOSE fillIndex=%d side=%s qty=%d entry=%.4f exit=%.4f points=%.2f realized=%.2f",
                    CHRIS_SCALP_NEW_AVG_BUILD, fillIndex, SideText(side),
                    closedQty, lot.EntryPrice, exitPrice, points, currency);
                sc.AddMessageToLog(msg, 0);
                AppendAudit(sc, state, state->LastSierraSignedQty,
                    pointValue, "SCALP_CLOSE", msg);
            }

            lot.Qty -= closedQty;
            remaining -= closedQty;
            state->SyntheticSignedQty -= side * closedQty;
            if (lot.Qty <= 0)
                state->ScalpLots.pop_back();
        }

        if (realizedCurrency != 0.0)
            state->BankedCreditCurrency += realizedCurrency;

        if (remaining > 0 && state->CoreQty > 0)
        {
            const int coreClosed = state->CoreQty < remaining
                ? state->CoreQty : remaining;
            state->CoreQty -= coreClosed;
            state->SyntheticSignedQty -= side * coreClosed;
            remaining -= coreClosed;

            if (logLevel >= 2)
            {
                SCString msg;
                msg.Format("[ScalpNewAvg %s] CORE_REDUCE fillIndex=%d side=%s qty=%d exit=%.4f coreQtyLeft=%d bankedUnchanged=%.2f",
                    CHRIS_SCALP_NEW_AVG_BUILD, fillIndex, SideText(side),
                    coreClosed, exitPrice, state->CoreQty,
                    state->BankedCreditCurrency);
                sc.AddMessageToLog(msg, 0);
                AppendAudit(sc, state, state->LastSierraSignedQty,
                    pointValue, "CORE_REDUCE", msg);
            }
        }

        if (state->CoreQty <= 0)
            state->CoreAvgPrice = 0.0;

        if (state->SyntheticSignedQty == 0)
        {
            CaptureFlatSummary(state, pointValue);
            state->ScalpLots.clear();
            state->CoreQty = 0;
            state->CoreAvgPrice = 0.0;
        }
    }

    static void ProcessSignedFill(SCStudyInterfaceRef sc, State* state,
        int signedFillQty, double fillPrice, int fillIndex, uint32_t orderId,
        const char* fillSymbol, const char* fillAccount,
        double pointValue, int coreContractTarget, int sierraSignedQty,
        int resetOnFlat, int logLevel)
    {
        if (state == NULL || signedFillQty == 0 || fillPrice <= 0.0)
            return;

        const int fillSide = SignFromQty(signedFillQty);
        int qtyRemaining = AbsInt(signedFillQty);

        if (logLevel >= 2)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] RAW_FILL fillIndex=%d orderId=%u fillSymbol=%s fillAcct=%s side=%s signedQty=%d price=%.4f beforeSynthQty=%d sierraQty=%d",
                CHRIS_SCALP_NEW_AVG_BUILD, fillIndex, (unsigned)orderId,
                fillSymbol != NULL ? fillSymbol : "",
                fillAccount != NULL ? fillAccount : "",
                SideText(fillSide), signedFillQty, fillPrice,
                state->SyntheticSignedQty, sierraSignedQty);
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, sierraSignedQty, pointValue,
                "RAW_FILL", msg);
        }

        if (state->SyntheticSignedQty != 0
            && SignFromQty(state->SyntheticSignedQty) != fillSide)
        {
            const int closeQty = qtyRemaining < AbsInt(state->SyntheticSignedQty)
                ? qtyRemaining : AbsInt(state->SyntheticSignedQty);
            CloseAgainstPosition(sc, state, closeQty, fillPrice, pointValue,
                fillIndex, logLevel);
            qtyRemaining -= closeQty;

            if (state->SyntheticSignedQty == 0 && resetOnFlat != 0)
                ClearPositionMath(state);
        }

        if (qtyRemaining <= 0)
        {
            AppendScalpAvgStepIfChanged(sc, state, pointValue, fillIndex,
                sierraSignedQty);
            return;
        }

        if (state->SyntheticSignedQty == 0)
        {
            ClearPositionMath(state);
            state->BankedCreditCurrency = 0.0;
        }

        const int effectiveCoreTarget = coreContractTarget > 0
            ? coreContractTarget
            : (state->CoreQty > 0 ? state->CoreQty : qtyRemaining);
        const int coreNeeded = effectiveCoreTarget > state->CoreQty
            ? effectiveCoreTarget - state->CoreQty : 0;
        const int coreAddQty = coreNeeded < qtyRemaining
            ? coreNeeded : qtyRemaining;

        if (coreAddQty > 0)
        {
            AddCoreQty(sc, state, fillSide, coreAddQty, fillPrice,
                fillIndex, pointValue, logLevel);
            qtyRemaining -= coreAddQty;
        }

        if (qtyRemaining > 0)
            AddScalpQty(sc, state, fillSide, qtyRemaining, fillPrice,
                fillIndex, pointValue, logLevel);

        AppendScalpAvgStepIfChanged(sc, state, pointValue, fillIndex,
            sierraSignedQty);
    }

    static void ProcessNewFills(SCStudyInterfaceRef sc, State* state,
        const s_SCPositionData& position, double pointValue,
        int coreContractTarget, int resetOnFlat, int logLevel)
    {
        if (state == NULL)
            return;

        const int fillCount = sc.GetOrderFillArraySize();
        const int sierraSignedQty =
            RoundedPositionQty(position.PositionQuantity);
        state->LastSierraSignedQty = sierraSignedQty;

        if (state->FillCursorInitialized == 0)
        {
            ClearPositionMath(state);
            state->FillCursorInitialized = 1;

            if (sierraSignedQty != 0)
            {
                const int startFill = FindOpenPositionStartFill(sc,
                    position, sierraSignedQty, fillCount);

                if (startFill >= 0)
                {
                    state->FallbackActive = 0;
                    state->FallbackAvgPrice = 0.0;
                    state->ProcessedFillCount = startFill;
                    if (logLevel >= 1)
                    {
                        SCString msg;
                        msg.Format("[ScalpNewAvg %s] BOOTSTRAP_OPEN_POSITION_FROM_FILLS startFill=%d currentFillCount=%d currentSierraQty=%d. Reconstructing current open campaign now.",
                            CHRIS_SCALP_NEW_AVG_BUILD, startFill,
                            fillCount, sierraSignedQty);
                        sc.AddMessageToLog(msg, 0);
                        AppendAudit(sc, state, sierraSignedQty,
                            pointValue, "BOOTSTRAP_OPEN_POSITION_FROM_FILLS",
                            msg);
                    }
                }
                else
                {
                    ActivatePositionFallback(sc, state, position,
                        sierraSignedQty, pointValue, fillCount, logLevel,
                        "OPEN_POSITION_NO_FILL_MATCH");
                    state->ProcessedFillCount = fillCount;
                    return;
                }
            }
            else
            {
                state->ProcessedFillCount = fillCount;
                if (logLevel >= 1)
                {
                    SCString msg;
                    msg.Format("[ScalpNewAvg %s] ARMED_FROM_FILL_CURSOR currentFillCount=%d currentSierraQty=%d. Waiting for NEXT filled order to start math.",
                        CHRIS_SCALP_NEW_AVG_BUILD, fillCount,
                        sierraSignedQty);
                    sc.AddMessageToLog(msg, 0);
                    AppendAudit(sc, state, sierraSignedQty,
                        pointValue, "ARMED_FROM_FILL_CURSOR", msg);
                }
                return;
            }
        }

        if (fillCount < state->ProcessedFillCount)
        {
            ClearPositionMath(state);
            state->ProcessedFillCount = fillCount;
            state->LastSierraSignedQty =
                RoundedPositionQty(position.PositionQuantity);

            if (state->LastSierraSignedQty != 0)
                ActivatePositionFallback(sc, state, position,
                    state->LastSierraSignedQty, pointValue, fillCount,
                    logLevel, "FILL_ARRAY_RESET_OPEN_POSITION");

            if (logLevel >= 1)
            {
                SCString msg;
                msg.Format("[ScalpNewAvg %s] FILL_ARRAY_RESET newFillCount=%d currentSierraQty=%d. Existing fill math cleared%s.",
                    CHRIS_SCALP_NEW_AVG_BUILD, fillCount,
                    state->LastSierraSignedQty,
                    state->LastSierraSignedQty != 0
                        ? "; live fallback line is active"
                        : "; waiting for next fill");
                sc.AddMessageToLog(msg, 0);
                AppendAudit(sc, state, state->LastSierraSignedQty,
                    pointValue, "FILL_ARRAY_RESET", msg);
            }
            return;
        }

        for (int i = state->ProcessedFillCount; i < fillCount; ++i)
        {
            s_SCOrderFillData fill;
            fill.Clear();
            sc.GetOrderFillEntry((unsigned int)i, fill);

            if (!FillMatchesChartAndAccount(fill, position, sc))
                continue;

            int signedFillQty = 0;
            double fillPrice = 0.0;
            if (!GetSignedFillQtyAndPrice(sc, fill, signedFillQty,
                fillPrice))
            {
                continue;
            }

            ProcessSignedFill(sc, state, signedFillQty,
                fillPrice, i, fill.InternalOrderID,
                fill.Symbol.GetChars(), fill.TradeAccount.GetChars(),
                pointValue, coreContractTarget, sierraSignedQty,
                resetOnFlat, logLevel);
            LogStateSummary(sc, state, sierraSignedQty, pointValue,
                logLevel, "AFTER_FILL");
        }

        state->ProcessedFillCount = fillCount;
        state->LastSierraSignedQty = sierraSignedQty;

        if (NeedsLivePositionFallbackSync(sc, state, position,
            sierraSignedQty))
        {
            ActivatePositionFallback(sc, state, position, sierraSignedQty,
                pointValue, fillCount, logLevel,
                state->SyntheticSignedQty == 0
                    ? "LIVE_POSITION_NO_USABLE_FILL"
                    : "LIVE_POSITION_FALLBACK_RESYNC");
        }
    }

    static void DrawLine(SCStudyInterfaceRef sc, int lineNumber,
        int beginIndex, int endIndex, double price, COLORREF color,
        int width, SubgraphLineStyles style)
    {
        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_LINE;
        tool.LineNumber = lineNumber;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.BeginIndex = beginIndex;
        tool.EndIndex = endIndex;
        tool.BeginValue = (float)price;
        tool.EndValue = (float)price;
        tool.Color = color;
        tool.LineWidth = width;
        tool.LineStyle = style;
        tool.ShowPrice = 0;
        tool.AllowSaveToChartbook = 0;
        sc.UseTool(tool);
    }

    static void DrawText(SCStudyInterfaceRef sc, int lineNumber,
        int beginIndex, double price, const SCString& text,
        COLORREF color, COLORREF backgroundColor, int fontSize)
    {
        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_TEXT;
        tool.LineNumber = lineNumber;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.BeginIndex = beginIndex;
        tool.BeginValue = (float)price;
        tool.Color = color;
        tool.FontBackColor = backgroundColor;
        tool.TransparentLabelBackground = 0;
        tool.FontSize = fontSize;
        tool.FontBold = 1;
        tool.FontFace = "Consolas";
        tool.TextAlignment = DT_LEFT | DT_VCENTER;
        tool.AllowSaveToChartbook = 0;
        tool.Text = text;
        sc.UseTool(tool);
    }

    static void DrawStatusText(SCStudyInterfaceRef sc, int lineNumber,
        const SCString& text, COLORREF color, int fontSize)
    {
        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_TEXT;
        tool.LineNumber = lineNumber;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.Region = 0;
        tool.UseRelativeVerticalValues = 1;
        tool.BeginDateTime = 2;
        tool.BeginValue = 92.0f;
        tool.Color = color;
        tool.FontBackColor = RGB(0, 0, 0);
        tool.TransparentLabelBackground = 0;
        tool.FontSize = fontSize;
        tool.FontBold = 1;
        tool.FontFace = "Consolas";
        tool.TextAlignment = DT_LEFT | DT_TOP;
        tool.AllowSaveToChartbook = 0;
        tool.Text = text;
        sc.UseTool(tool);
    }

    static void DrawRelativeReadoutLine(SCStudyInterfaceRef sc, int lineNumber,
        int xPercent, double yPercent, const SCString& text, COLORREF color,
        COLORREF backgroundColor, int fontSize)
    {
        s_UseTool tool;
        tool.Clear();
        tool.ChartNumber = sc.ChartNumber;
        tool.DrawingType = DRAWING_TEXT;
        tool.LineNumber = lineNumber;
        tool.AddMethod = UTAM_ADD_OR_ADJUST;
        tool.Region = 0;
        tool.UseRelativeVerticalValues = 1;
        tool.BeginDateTime = xPercent;
        tool.BeginValue = (float)yPercent;
        tool.Color = color;
        tool.FontBackColor = backgroundColor;
        tool.TransparentLabelBackground = 0;
        tool.FontSize = fontSize;
        tool.FontBold = 1;
        tool.FontFace = "Consolas";
        tool.TextAlignment = DT_LEFT | DT_TOP;
        tool.AllowSaveToChartbook = 0;
        tool.DrawUnderneathMainGraph = 0;
        tool.Text = text;
        sc.UseTool(tool);
    }

    static void DeleteBigReadout(SCStudyInterfaceRef sc)
    {
        for (int i = 0; i < 8; ++i)
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 40 + i);
    }

    static void DrawBigReadout(SCStudyInterfaceRef sc, const State* state,
        int side, int absQty, double currentPrice, double effectiveAvg,
        double pointValue)
    {
        if (state == NULL || sc.Input[IN_SHOW_BIG_READOUT].GetYesNo() == 0)
        {
            DeleteBigReadout(sc);
            return;
        }

        const int x = max(0, sc.Input[IN_BIG_READOUT_X_PERCENT].GetInt());
        const int y = max(0, sc.Input[IN_BIG_READOUT_Y_PERCENT].GetInt());
        const int fontSize = max(10,
            sc.Input[IN_BIG_READOUT_FONT_SIZE].GetInt());
        const double points = PointsVsAverage(side, currentPrice,
            effectiveAvg);
        const double halfBackPrice = RoundToTick(sc,
            0.5 * (currentPrice + effectiveAvg));

        const COLORREF adverseColor =
            sc.Input[IN_BIG_READOUT_ADVERSE_COLOR].GetColor();
        const COLORREF favorableColor =
            sc.Input[IN_BIG_READOUT_FAVORABLE_COLOR].GetColor();
        const COLORREF textColor = sc.Input[IN_TEXT_COLOR].GetColor();
        const COLORREF avgColor = sc.Input[IN_EFFECTIVE_AVG_COLOR].GetColor();
        const COLORREF background = RGB(0, 0, 0);
        const COLORREF pointsColor = points < 0.0
            ? adverseColor : favorableColor;

        SCString line;
        line.Format("%s %.2f",
            state->FallbackActive != 0 ? "UNVERIFIED AVG" : "REAL AVG",
            effectiveAvg);
        DrawRelativeReadoutLine(sc, LINE_BASE + 40, x, (double)y,
            line, avgColor, background, fontSize);

        line.Format("%s %.2f POINTS",
            points < 0.0 ? "AGAINST" : "IN FAVOR", points);
        DrawRelativeReadoutLine(sc, LINE_BASE + 41, x,
            (double)y + 7.0, line, pointsColor, background,
            max(10, fontSize - 2));

        line.Format("NOW %.2f  HALF BACK %.2f",
            currentPrice, halfBackPrice);
        DrawRelativeReadoutLine(sc, LINE_BASE + 42, x,
            (double)y + 13.0, line, textColor, background,
            max(8, fontSize - 8));

        line.Format("QTY %d  CORE %d  SCALP %d  CREDIT $%.0f",
            absQty, state->CoreQty, OpenScalpQty(state),
            state->BankedCreditCurrency);
        DrawRelativeReadoutLine(sc, LINE_BASE + 43, x,
            (double)y + 18.0, line, textColor, background,
            max(8, fontSize - 10));

        line.Format("%s",
            state->FallbackActive != 0
                ? "FILL MATCH FAILED - USING POSITION AVG"
                : "$250/$500/$750/$1000 from REAL AVG");
        DrawRelativeReadoutLine(sc, LINE_BASE + 44, x,
            (double)y + 23.0, line, textColor, background,
            max(8, fontSize - 12));
    }

    static void DrawStudy(SCStudyInterfaceRef sc, State* state,
        const s_SCPositionData& position, double pointValue)
    {
        if (state == NULL || sc.ArraySize <= 0)
        {
            DeleteDrawings(sc);
            return;
        }

        const int sierraSignedQty =
            RoundedPositionQty(position.PositionQuantity);
        const int side = SignFromQty(state->SyntheticSignedQty);
        const int absQty = AbsInt(state->SyntheticSignedQty);
        const int fontSize = max(6, sc.Input[IN_FONT_SIZE].GetInt());
        const COLORREF textColor = sc.Input[IN_TEXT_COLOR].GetColor();

        if (absQty <= 0 || side == 0 || pointValue <= 0.0)
        {
            DeleteDrawings(sc);
            SCString status;
            if (!state->LastFlatSummary.IsEmpty())
                status = state->LastFlatSummary;
            else
                status.Format("ScalpNewAvg %s FLAT - waiting for fills",
                    CHRIS_SCALP_NEW_AVG_BUILD);
            DrawStatusText(sc, LINE_BASE + 30, status, textColor, fontSize);
            return;
        }

        const double effectiveAvg = RoundToTick(sc,
            EffectiveAveragePrice(state, pointValue));
        const double grossAvg = RoundToTick(sc, GrossSyntheticAverage(state));
        const double coreAvg = RoundToTick(sc, state->CoreAvgPrice);
        const double sierraAvg = RoundToTick(sc, position.AveragePrice);
        const double currentPrice = RoundToTick(sc,
            sc.LastTradePrice > 0.0f ? (double)sc.LastTradePrice
                : effectiveAvg);

        const int lastIndex = sc.ArraySize - 1;
        const int barsBack = max(1, sc.Input[IN_LINE_BARS_BACK].GetInt());
        const int forwardBars = max(1, sc.Input[IN_LINE_FORWARD_BARS].GetInt());
        const int labelOffset = max(0, sc.Input[IN_LABEL_OFFSET_BARS].GetInt());
        const int beginIndex = max(0, lastIndex - barsBack + 1);
        const int endIndex = lastIndex + forwardBars;
        const int labelIndex = endIndex + labelOffset;
        const int lineWidth = max(1, sc.Input[IN_LINE_WIDTH].GetInt());
        const COLORREF coreColor = sc.Input[IN_CORE_AVG_COLOR].GetColor();
        const COLORREF sierraColor = sc.Input[IN_SIERRA_AVG_COLOR].GetColor();
        const COLORREF avgColor = sc.Input[IN_EFFECTIVE_AVG_COLOR].GetColor();
        const COLORREF targetColor = sc.Input[IN_TARGET_COLOR].GetColor();
        const COLORREF creditColor = state->BankedCreditCurrency >= 0.0
            ? avgColor : sc.Input[IN_NEGATIVE_CREDIT_COLOR].GetColor();
        const COLORREF backgroundColor = RGB(0, 0, 0);

        if (sc.Input[IN_SHOW_SIERRA_AVG].GetYesNo() != 0 && sierraAvg > 0.0)
        {
            DrawLine(sc, LINE_BASE + 0, beginIndex, endIndex, sierraAvg,
                sierraColor, max(1, lineWidth - 1), LINESTYLE_DOT);
            SCString label;
            label.Format("SIERRA AVG ignored %.2f", sierraAvg);
            DrawText(sc, LINE_BASE + 1, labelIndex, sierraAvg, label,
                textColor, backgroundColor, fontSize);
        }
        else
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 0);
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 1);
        }

        if (sc.Input[IN_SHOW_CORE_AVG].GetYesNo() != 0 && coreAvg > 0.0)
        {
            DrawLine(sc, LINE_BASE + 2, beginIndex, endIndex, coreAvg,
                coreColor, lineWidth, LINESTYLE_DASH);
            SCString label;
            label.Format("CORE AVG %.2f qty=%d", coreAvg, state->CoreQty);
            DrawText(sc, LINE_BASE + 3, labelIndex, coreAvg, label,
                textColor, backgroundColor, fontSize);
        }
        else
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 2);
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 3);
        }

        if (sc.Input[IN_SHOW_EFFECTIVE_AVG].GetYesNo() != 0)
        {
            DrawLine(sc, LINE_BASE + 4, beginIndex, endIndex, effectiveAvg,
                creditColor, lineWidth + 1, LINESTYLE_SOLID);
            SCString label;
            label.Format("%s %.2f  credit $%.0f",
                state->FallbackActive != 0 ? "UNVERIFIED AVG" : "NEW AVG",
                effectiveAvg, state->BankedCreditCurrency);
            DrawText(sc, LINE_BASE + 5, labelIndex, effectiveAvg, label,
                textColor, backgroundColor, fontSize);
        }
        else
        {
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 4);
            sc.DeleteACSChartDrawing(sc.ChartNumber,
                TOOL_DELETE_CHARTDRAWING, LINE_BASE + 5);
        }

        const double targets[4] =
        {
            (double)sc.Input[IN_TARGET_1_DOLLARS].GetFloat(),
            (double)sc.Input[IN_TARGET_2_DOLLARS].GetFloat(),
            (double)sc.Input[IN_TARGET_3_DOLLARS].GetFloat(),
            (double)sc.Input[IN_TARGET_4_DOLLARS].GetFloat()
        };
        std::vector<double> profitLines;
        ParseProfitLines(sc.Input[IN_PROFIT_LINES].GetString(), targets,
            profitLines);

        if (sc.Input[IN_SHOW_TARGET_LINES].GetYesNo() != 0)
        {
            for (int i = 0; i < (int)profitLines.size(); ++i)
            {
                if (profitLines[i] <= 0.0)
                    continue;

                const double targetPrice = RoundToTick(sc,
                    TargetPriceForDollars(side, effectiveAvg, absQty,
                        profitLines[i], pointValue));
                const int lineNumber = LINE_BASE + 10 + i * 2;
                DrawLine(sc, lineNumber, beginIndex, endIndex, targetPrice,
                    targetColor, lineWidth, LINESTYLE_DASH);

                SCString label;
                label.Format("+$%.0f  %.2f", profitLines[i], targetPrice);
                DrawText(sc, lineNumber + 1, beginIndex, targetPrice, label,
                    textColor, backgroundColor, fontSize);
            }

            for (int i = (int)profitLines.size(); i < 12; ++i)
            {
                const int lineNumber = LINE_BASE + 10 + i * 2;
                sc.DeleteACSChartDrawing(sc.ChartNumber,
                    TOOL_DELETE_CHARTDRAWING, lineNumber);
                sc.DeleteACSChartDrawing(sc.ChartNumber,
                    TOOL_DELETE_CHARTDRAWING, lineNumber + 1);
            }
        }
        else
        {
            for (int i = 0; i < 24; ++i)
                sc.DeleteACSChartDrawing(sc.ChartNumber,
                    TOOL_DELETE_CHARTDRAWING, LINE_BASE + 10 + i);
        }

        SCString status;
        status.Format("ScalpNewAvg %s %s%s synthQty=%d SierraQty=%d core=%d scalp=%d coreAvg=%.2f gross=%.2f new=%.2f credit=$%.0f point=$%.2f%s",
            CHRIS_SCALP_NEW_AVG_BUILD, SideText(side),
            state->FallbackActive != 0 ? " UNVERIFIED" : "",
            state->SyntheticSignedQty, sierraSignedQty, state->CoreQty,
            OpenScalpQty(state), coreAvg, grossAvg, effectiveAvg,
            state->BankedCreditCurrency, pointValue,
            state->SyntheticSignedQty != sierraSignedQty
                ? " SYNC MISMATCH" : "");
        DrawStatusText(sc, LINE_BASE + 30, status, textColor, fontSize);
        DrawBigReadout(sc, state, side, absQty, currentPrice,
            effectiveAvg, pointValue);
    }
}

SCSFExport scsf_Chris_Scalp_New_Avg_Price(SCStudyInterfaceRef sc)
{
    using namespace ScalpNewAvg;

    if (sc.LastCallToFunction)
    {
        void*& ptr = sc.GetPersistentPointer(PERSIST_SLOT_STATE);
        if (ptr != NULL)
        {
            State* state = (State*)ptr;
            DisableScalpAvgPublisher(state);
            CloseScalpAvgPublisher(state);
            delete state;
            ptr = NULL;
        }
        DeleteDrawings(sc);
        return;
    }

    if (sc.SetDefaults)
    {
#ifdef CHRIS_SCALP_DOM_EXTERNAL_GRAPH_NAME
        sc.GraphName = "06_DOM_SCALP_AVG";
#else
        sc.GraphName = "Chris - Scalp New Avg Price";
#endif
        sc.StudyDescription =
            "Display-only own-fill average tracker. Uses order fills, not Sierra's AveragePrice, to classify core vs scalp lots, bank scalp credit, and draw the improved/new average plus dollar target lines.";
        sc.GraphRegion = 0;
        sc.AutoLoop = 0;
        sc.UpdateAlways = 1;
        sc.GraphDrawType = GDT_BLANK;
        sc.ValueFormat = VALUEFORMAT_INHERITED;
        sc.DrawZeros = 0;

        sc.Input[IN_ENABLED].Name = "Enabled";
        sc.Input[IN_ENABLED].SetYesNo(1);

        sc.Input[IN_POINT_VALUE_OVERRIDE].Name = "Point Value Override (0 = Symbol)";
        sc.Input[IN_POINT_VALUE_OVERRIDE].SetFloat(0.0f);
        sc.Input[IN_POINT_VALUE_OVERRIDE].SetFloatLimits(0.0f, 10000.0f);

        sc.Input[IN_CORE_CONTRACTS].Name = "Core/Starter Contracts (0 = Auto First Fill)";
        sc.Input[IN_CORE_CONTRACTS].SetInt(0);
        sc.Input[IN_CORE_CONTRACTS].SetIntLimits(0, 10000);

        sc.Input[IN_REBUILD_FROM_FILL_HISTORY_NOW].Name = "Rebuild From Fill History Now";
        sc.Input[IN_REBUILD_FROM_FILL_HISTORY_NOW].SetYesNo(0);

        sc.Input[IN_CLEAR_START_NEXT_FILL_NOW].Name = "Clear and Start From Next Fill Now";
        sc.Input[IN_CLEAR_START_NEXT_FILL_NOW].SetYesNo(0);

        sc.Input[IN_RESET_ON_FLAT].Name = "Clear Math When Flat";
        sc.Input[IN_RESET_ON_FLAT].SetYesNo(0);

        sc.Input[IN_SHOW_SIERRA_AVG].Name = "Show Sierra Avg Line (Ignored)";
        sc.Input[IN_SHOW_SIERRA_AVG].SetYesNo(0);

        sc.Input[IN_SHOW_CORE_AVG].Name = "Show Core Avg Line";
        sc.Input[IN_SHOW_CORE_AVG].SetYesNo(1);

        sc.Input[IN_SHOW_EFFECTIVE_AVG].Name = "Show New Avg Line";
        sc.Input[IN_SHOW_EFFECTIVE_AVG].SetYesNo(1);

        sc.Input[IN_SHOW_TARGET_LINES].Name = "Show Profit Target Lines";
        sc.Input[IN_SHOW_TARGET_LINES].SetYesNo(1);

        sc.Input[IN_TARGET_1_DOLLARS].Name = "Profit Target 1 Dollars";
        sc.Input[IN_TARGET_1_DOLLARS].SetFloat(250.0f);
        sc.Input[IN_TARGET_1_DOLLARS].SetFloatLimits(0.0f, 1000000.0f);

        sc.Input[IN_TARGET_2_DOLLARS].Name = "Profit Target 2 Dollars";
        sc.Input[IN_TARGET_2_DOLLARS].SetFloat(500.0f);
        sc.Input[IN_TARGET_2_DOLLARS].SetFloatLimits(0.0f, 1000000.0f);

        sc.Input[IN_TARGET_3_DOLLARS].Name = "Profit Target 3 Dollars";
        sc.Input[IN_TARGET_3_DOLLARS].SetFloat(750.0f);
        sc.Input[IN_TARGET_3_DOLLARS].SetFloatLimits(0.0f, 1000000.0f);

        sc.Input[IN_TARGET_4_DOLLARS].Name = "Profit Target 4 Dollars";
        sc.Input[IN_TARGET_4_DOLLARS].SetFloat(1000.0f);
        sc.Input[IN_TARGET_4_DOLLARS].SetFloatLimits(0.0f, 1000000.0f);

        sc.Input[IN_LINE_BARS_BACK].Name = "Line Starts Bars Back";
        sc.Input[IN_LINE_BARS_BACK].SetInt(100);
        sc.Input[IN_LINE_BARS_BACK].SetIntLimits(1, 5000);

        sc.Input[IN_LINE_FORWARD_BARS].Name = "Line Forward Bars";
        sc.Input[IN_LINE_FORWARD_BARS].SetInt(40);
        sc.Input[IN_LINE_FORWARD_BARS].SetIntLimits(1, 1000);

        sc.Input[IN_LABEL_OFFSET_BARS].Name = "Label Offset Bars";
        sc.Input[IN_LABEL_OFFSET_BARS].SetInt(2);
        sc.Input[IN_LABEL_OFFSET_BARS].SetIntLimits(0, 200);

        sc.Input[IN_SIERRA_AVG_COLOR].Name = "Sierra Avg Color";
        sc.Input[IN_SIERRA_AVG_COLOR].SetColor(RGB(120, 120, 120));

        sc.Input[IN_CORE_AVG_COLOR].Name = "Core Avg Color";
        sc.Input[IN_CORE_AVG_COLOR].SetColor(RGB(0, 180, 255));

        sc.Input[IN_EFFECTIVE_AVG_COLOR].Name = "New Avg Color";
        sc.Input[IN_EFFECTIVE_AVG_COLOR].SetColor(RGB(255, 215, 0));

        sc.Input[IN_TARGET_COLOR].Name = "Profit Target Color";
        sc.Input[IN_TARGET_COLOR].SetColor(RGB(0, 220, 120));

        sc.Input[IN_NEGATIVE_CREDIT_COLOR].Name = "Negative Credit Color";
        sc.Input[IN_NEGATIVE_CREDIT_COLOR].SetColor(RGB(255, 80, 80));

        sc.Input[IN_TEXT_COLOR].Name = "Text Color";
        sc.Input[IN_TEXT_COLOR].SetColor(RGB(255, 255, 255));

        sc.Input[IN_LINE_WIDTH].Name = "Line Width";
        sc.Input[IN_LINE_WIDTH].SetInt(2);
        sc.Input[IN_LINE_WIDTH].SetIntLimits(1, 10);

        sc.Input[IN_FONT_SIZE].Name = "Font Size";
        sc.Input[IN_FONT_SIZE].SetInt(9);
        sc.Input[IN_FONT_SIZE].SetIntLimits(6, 24);

        sc.Input[IN_LOG_LEVEL].Name = "Log Level (0=Silent, 1=Startup, 2=Fill Audit)";
        sc.Input[IN_LOG_LEVEL].SetInt(2);
        sc.Input[IN_LOG_LEVEL].SetIntLimits(0, 2);

        sc.Input[IN_WRITE_CSV_LOG].Name = "Write CSV Audit Log";
        sc.Input[IN_WRITE_CSV_LOG].SetYesNo(1);

        sc.Input[IN_CSV_LOG_FILE_NAME].Name = "CSV Audit Log File Name";
        sc.Input[IN_CSV_LOG_FILE_NAME].SetString("ScalpNewAvg_audit.csv");

        sc.Input[IN_SHOW_BIG_READOUT].Name = "Show Big Avg/Against Readout";
        sc.Input[IN_SHOW_BIG_READOUT].SetYesNo(1);

        sc.Input[IN_BIG_READOUT_FONT_SIZE].Name = "Big Readout Font Size";
        sc.Input[IN_BIG_READOUT_FONT_SIZE].SetInt(28);
        sc.Input[IN_BIG_READOUT_FONT_SIZE].SetIntLimits(10, 80);

        sc.Input[IN_BIG_READOUT_X_PERCENT].Name = "Big Readout X Percent";
        sc.Input[IN_BIG_READOUT_X_PERCENT].SetInt(2);
        sc.Input[IN_BIG_READOUT_X_PERCENT].SetIntLimits(0, 95);

        sc.Input[IN_BIG_READOUT_Y_PERCENT].Name = "Big Readout Y Percent";
        sc.Input[IN_BIG_READOUT_Y_PERCENT].SetInt(8);
        sc.Input[IN_BIG_READOUT_Y_PERCENT].SetIntLimits(0, 95);

        sc.Input[IN_BIG_READOUT_ADVERSE_COLOR].Name = "Big Readout Adverse Color";
        sc.Input[IN_BIG_READOUT_ADVERSE_COLOR].SetColor(RGB(255, 80, 80));

        sc.Input[IN_BIG_READOUT_FAVORABLE_COLOR].Name = "Big Readout Favorable Color";
        sc.Input[IN_BIG_READOUT_FAVORABLE_COLOR].SetColor(RGB(0, 255, 120));

        sc.Input[IN_PROFIT_LINES].Name = "Profit Lines";
        sc.Input[IN_PROFIT_LINES].SetString("250,500,750,1000");

        return;
    }

    void*& ptr = sc.GetPersistentPointer(PERSIST_SLOT_STATE);
    State* state = (State*)ptr;
    if (state == NULL)
    {
        state = new State();
        ptr = state;
    }

    const int logLevel = sc.Input[IN_LOG_LEVEL].GetInt();
    if (state->StartupLogged == 0 && logLevel >= 1)
    {
        SCString msg;
        msg.Format("[ScalpNewAvg %s] Loaded. Uses order fills for math; Sierra AveragePrice is ignored.",
            CHRIS_SCALP_NEW_AVG_BUILD);
        sc.AddMessageToLog(msg, 0);
        AppendAuditHeader(sc);
        AppendAudit(sc, state, state->LastSierraSignedQty, 0.0,
            "LOADED", msg);
        state->StartupLogged = 1;
    }

    if (sc.Input[IN_ENABLED].GetYesNo() == 0)
    {
        DeleteDrawings(sc);
        DisableScalpAvgPublisher(state);
        return;
    }

    s_SCPositionData position;
    if (sc.GetTradePosition(position) == 0)
    {
        DeleteDrawings(sc);
        DisableScalpAvgPublisher(state);
        if (logLevel >= 1)
            sc.AddMessageToLog("[ScalpNewAvg] sc.GetTradePosition failed.", 0);
        return;
    }

    const double pointValue = PointValue(sc,
        (double)sc.Input[IN_POINT_VALUE_OVERRIDE].GetFloat());
    if (pointValue <= 0.0)
    {
        DeleteDrawings(sc);
        DisableScalpAvgPublisher(state);
        if (logLevel >= 1)
            sc.AddMessageToLog("[ScalpNewAvg] Point value is 0. Set Point Value Override.", 0);
        return;
    }

    if (sc.Input[IN_CLEAR_START_NEXT_FILL_NOW].GetYesNo() != 0)
    {
        ClearPositionMath(state);
        state->ProcessedFillCount = sc.GetOrderFillArraySize();
        state->LastFlatSummary = "";
        sc.Input[IN_CLEAR_START_NEXT_FILL_NOW].SetYesNo(0);
        DeleteDrawings(sc);
        if (logLevel >= 1)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] Cleared. Starting from next fill.",
                CHRIS_SCALP_NEW_AVG_BUILD);
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, state->LastSierraSignedQty,
                pointValue, "CLEAR_START_NEXT_FILL", msg);
        }
    }

    if (sc.Input[IN_REBUILD_FROM_FILL_HISTORY_NOW].GetYesNo() != 0)
    {
        ResetEverything(state);
        sc.Input[IN_REBUILD_FROM_FILL_HISTORY_NOW].SetYesNo(0);
        if (logLevel >= 1)
        {
            SCString msg;
            msg.Format("[ScalpNewAvg %s] Rebuilding from fill history.",
                CHRIS_SCALP_NEW_AVG_BUILD);
            sc.AddMessageToLog(msg, 0);
            AppendAudit(sc, state, state->LastSierraSignedQty,
                pointValue, "REBUILD_FROM_HISTORY", msg);
        }
    }

    const int coreContracts = max(0, sc.Input[IN_CORE_CONTRACTS].GetInt());
    const int resetOnFlat = sc.Input[IN_RESET_ON_FLAT].GetYesNo();

    ProcessNewFills(sc, state, position, pointValue,
        coreContracts, resetOnFlat, logLevel);

    if (resetOnFlat != 0
        && RoundedPositionQty(position.PositionQuantity) == 0
        && state->SyntheticSignedQty == 0)
    {
        ClearPositionMath(state);
    }

    DrawStudy(sc, state, position, pointValue);
    PublishScalpAvgSnapshot(sc, state, position, pointValue);
}

#undef CHRIS_SCALP_DOM_EXTERNAL_GRAPH_NAME
#undef scsf_Chris_Scalp_New_Avg_Price
#undef SCDLLName
#define SCDLLName(name)
#include "sierrachart.h"
#include <windows.h>
#include <algorithm>
#include <cstdint>
#include <cstring>
#include <cmath>
#include <cstdio>
#include <deque>
#include <unordered_map>
#include <vector>

SCDLLName("Chris Studies - DOM Stats")

namespace ChrisDOMStats
{
    static constexpr const char* BUILD =
        "BUILD_056_MBO_TAGS_ON_HISTOGRAM";
    static constexpr const char* MAPPING_NAME =
        "Local\\ChrisStudies_DOMStats_v6";
    static constexpr const char* BRIDGE_MAPPING_NAME =
        "Local\\ChrisStudies_DOMBridge_v1";
    static constexpr const char* COMMAND_MAPPING_NAME =
        "Local\\ChrisStudies_OrderBridge_CMD_v1";
    static constexpr const char* STATUS_MAPPING_NAME =
        "Local\\ChrisStudies_OrderBridge_STAT_v1";
    static constexpr const char* WORKING_ORDERS_MAPPING_NAME =
        "Local\\ChrisStudies_OrderBridge_WORK_v1";
    static constexpr const char* TAPE_MAPPING_NAME =
        "Local\\ChrisStudies_DOMTape_v1";
    static constexpr const char* DISPLAY_BUBBLES_MAPPING_NAME =
        "Local\\ChrisStudies_DOMRecentTradesDisplay_v1";
    static constexpr const char* ORDER_BRIDGE_LOG_PATH =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\domstats_sierra_order_bridge.log";
    static constexpr const char* ORDER_BRIDGE_ACS_LOG_PATH =
        "D:\\Sierra\\SierraChart\\ACS_Source\\chris_dom_sierra_order_bridge.log";
    static constexpr const char* TAPE_AUDIT_LOG_PATH =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\domstats_sierra_tape_audit.csv";
    static constexpr bool ORDER_BRIDGE_VERBOSE_LOGGING = true;
    static constexpr bool TAPE_AUDIT_LOGGING = false;
    static constexpr bool WORKING_ORDER_SNAPSHOT_DEBUG = false;
    static constexpr uint32_t LAYOUT_VERSION = 6;
    static constexpr uint32_t BRIDGE_LAYOUT_VERSION = 1;
    static constexpr int MAX_LEVELS = 500;
    static constexpr int HEADER_SIZE = 128;
    static constexpr int MBO_TAGS_PER_SIDE = 4;
    static constexpr int LEVEL_SIZE = 104;
    static constexpr int MAPPING_SIZE = HEADER_SIZE + MAX_LEVELS * LEVEL_SIZE;
    static constexpr int MBO_ORDER_SCAN_CAP = 64;
    static constexpr int MBO_SCAN_DEPTH_LEVELS_PER_SIDE = 80;
    static constexpr int MBO_MIN_ORDER_QTY = 1;
    static constexpr int BRIDGE_MAPPING_SIZE = 128;
    static constexpr int RING_SLOT_COUNT = 64;
    static constexpr int RING_SLOT_MASK = RING_SLOT_COUNT - 1;
    static constexpr int RING_HEADER_SIZE = 128;
    static constexpr int RING_SLOT_SIZE = 128;
    static constexpr int RING_MAPPING_SIZE =
        RING_HEADER_SIZE + RING_SLOT_COUNT * RING_SLOT_SIZE;
    static constexpr uint32_t WORKING_ORDERS_LAYOUT_VERSION = 1;
    static constexpr int MAX_WORKING_ORDERS = 64;
    static constexpr int WORKING_ORDERS_HEADER_SIZE = 128;
    static constexpr int WORKING_ORDER_SLOT_SIZE = 32;
    static constexpr int WORKING_ORDERS_MAPPING_SIZE =
        WORKING_ORDERS_HEADER_SIZE
        + MAX_WORKING_ORDERS * WORKING_ORDER_SLOT_SIZE;
    static constexpr uint32_t TAPE_LAYOUT_VERSION = 1;
    static constexpr int MAX_TAPE_TRADES = 512;
    static constexpr int TAPE_HEADER_SIZE = 128;
    static constexpr int TAPE_TRADE_SLOT_SIZE = 64;
    static constexpr int TAPE_MAPPING_SIZE =
        TAPE_HEADER_SIZE + MAX_TAPE_TRADES * TAPE_TRADE_SLOT_SIZE;
    static constexpr uint32_t DISPLAY_BUBBLES_LAYOUT_VERSION = 1;
    static constexpr int MAX_DISPLAY_BUBBLES = 256;
    static constexpr int MAX_DISPLAY_ZONES = 32;
    static constexpr int DISPLAY_BUBBLES_HEADER_SIZE = 128;
    static constexpr int DISPLAY_BUBBLE_SLOT_SIZE = 64;
    static constexpr int DISPLAY_ZONE_SLOT_SIZE = 72;
    static constexpr int DISPLAY_BUBBLES_MAPPING_SIZE =
        DISPLAY_BUBBLES_HEADER_SIZE
        + MAX_DISPLAY_BUBBLES * DISPLAY_BUBBLE_SLOT_SIZE
        + MAX_DISPLAY_ZONES * DISPLAY_ZONE_SLOT_SIZE;
    static constexpr uint32_t CMD_NOP = 0;
    static constexpr uint32_t CMD_CANCEL_ALL = 1;
    static constexpr uint32_t CMD_CANCEL_ORDER = 2;
    static constexpr uint32_t CMD_FLATTEN = 3;
    static constexpr uint32_t CMD_BUY_LIMIT = 10;
    static constexpr uint32_t CMD_SELL_LIMIT = 11;
    static constexpr uint32_t CMD_MOVE_ORDER = 20;
    static constexpr uint32_t CMD_MOVE_LIMITS_DOWN = 30;
    static constexpr uint32_t CMD_MOVE_LIMITS_UP = 31;
    static constexpr uint32_t CMD_FLAG_STOP_ONLY = 1;
    static constexpr uint32_t STATUS_ACCEPTED = 0;
    static constexpr uint32_t STATUS_REJECTED = 1;
    static constexpr int RECENT_TRADE_WINDOW_MS = 5000;
    static constexpr int DISPLAY_TRADE_WINDOW_MS = 5000;
    static constexpr int DISPLAY_FLOW_STACK_MS = 1200;
    static constexpr int RECENT_TRADE_SCAN_CAP = 3000;
    static constexpr double SIM_PROBE_OFFSET_POINTS = 20.0;
    static constexpr int PERSISTENT_MAPPING_HANDLE = 1;
    static constexpr int PERSISTENT_MAPPING_VIEW = 2;
    static constexpr int PERSISTENT_BRIDGE_HANDLE = 3;
    static constexpr int PERSISTENT_BRIDGE_VIEW = 4;
    static constexpr int PERSISTENT_COMMAND_HANDLE = 5;
    static constexpr int PERSISTENT_COMMAND_VIEW = 6;
    static constexpr int PERSISTENT_STATUS_HANDLE = 7;
    static constexpr int PERSISTENT_STATUS_VIEW = 8;
    static constexpr int PERSISTENT_WORKING_ORDERS_HANDLE = 9;
    static constexpr int PERSISTENT_WORKING_ORDERS_VIEW = 10;
    static constexpr int PERSISTENT_TAPE_HANDLE = 11;
    static constexpr int PERSISTENT_TAPE_VIEW = 12;
    static constexpr int PERSISTENT_RUNTIME_STATE = 13;
    static constexpr int PERSISTENT_DISPLAY_BUBBLES_HANDLE = 14;
    static constexpr int PERSISTENT_DISPLAY_BUBBLES_VIEW = 15;
    static constexpr int PERSISTENT_VERSION_LABEL_INDEX = 101;
    static constexpr int PERSISTENT_VERSION_LABEL_SECOND = 102;
    static constexpr int INPUT_ENABLE_ORDER_BRIDGE_COMMANDS = 0;
    static constexpr int INPUT_ENABLE_MANUAL_OCO_BRACKETS = 1;
    static constexpr int INPUT_MARKET_DATA_CHANNEL_SUFFIX = 2;
    static constexpr int LINE_VERSION_LABEL = 7385001;
    static constexpr const char* BRACKET_TAG_PREFIX = "DOMSTATS BRACKET";

    struct DepthLevel
    {
        double Price;
        double BidQty;
        double AskQty;
        double RecentBidQty;
        double RecentAskQty;
        double BidMboQty[MBO_TAGS_PER_SIDE];
        double AskMboQty[MBO_TAGS_PER_SIDE];
    };

    struct TradeTapeSlot
    {
        uint32_t Sequence;
        int32_t Side;
        double Price;
        double Volume;
        int64_t DateTimeMs;
        uint32_t NumberOfTrades;
        int32_t Unbundled;
        uint8_t Reserved[24];
    };

    struct DisplayBubbleSlot
    {
        uint32_t Sequence;
        int32_t Side;
        double Price;
        double Volume;
        int64_t DateTimeMs;
        int32_t TradeCount;
        int32_t FirstSerial;
        int32_t LastSerial;
        int32_t ColumnIndex;
        uint8_t Reserved[16];
    };

    struct DisplayZoneSlot
    {
        int32_t ZoneType;
        int32_t Direction;
        double Low;
        double High;
        double Level1382;
        double Level1618;
        double Level2000;
        uint8_t Reserved[24];
    };

    struct RecentTradeRecord
    {
        uint32_t Sequence;
        int64_t PriceTick;
        double Price;
        double Volume;
        bool IsAsk;
        int64_t DateTimeMs;
        uint32_t NumberOfTrades;
        int32_t Unbundled;
    };

    struct RecentVolumeBucket
    {
        double BidVolume;
        double AskVolume;

        RecentVolumeBucket()
            : BidVolume(0.0),
              AskVolume(0.0)
        {
        }
    };

    struct TrackedBracket
    {
        int64_t ParentOrderId = 0;
        int Side = 0;
        int Qty = 0;
        double EntryLimitPrice = 0.0;
        int TargetPoints = 0;
        int StopPoints = 0;
        int FilledQty = 0;
        int RemainingExitQty = 0;
        int64_t TargetOrderId = 0;
        int64_t StopOrderId = 0;
        int Complete = 0;
    };

    struct RuntimeState
    {
        uint32_t LastTimeSalesSequence;
        int64_t LatestTradeDateTimeMs;
        int64_t LatestTradeSystemUnixMs;
        std::deque<RecentTradeRecord> RecentTrades;
        std::deque<RecentTradeRecord> DisplayTrades;
        std::unordered_map<int64_t, RecentVolumeBucket> RecentVolumeByTick;
        std::vector<TradeTapeSlot> TapeTradesScratch;
        std::vector<DisplayBubbleSlot> DisplayBubblesScratch;
        std::vector<TrackedBracket> Brackets;
        int LastPublishedTapeCount;
        uint32_t LastPublishedTapeNewestSequence;
        int LastPublishedDisplayBubbleCount;
        uint32_t LastPublishedDisplayBubbleNewestSequence;
        int BracketFillCursorInitialized;
        int LastBracketFillCount;

        RuntimeState()
            : LastTimeSalesSequence(0),
              LatestTradeDateTimeMs(0),
              LatestTradeSystemUnixMs(0),
              RecentTrades(),
              DisplayTrades(),
              RecentVolumeByTick(),
              TapeTradesScratch(),
              DisplayBubblesScratch(),
              Brackets(),
              LastPublishedTapeCount(0),
              LastPublishedTapeNewestSequence(0),
              LastPublishedDisplayBubbleCount(0),
              LastPublishedDisplayBubbleNewestSequence(0),
              BracketFillCursorInitialized(0),
              LastBracketFillCount(0)
        {
            RecentVolumeByTick.reserve(RECENT_TRADE_SCAN_CAP);
            TapeTradesScratch.reserve(MAX_TAPE_TRADES);
            DisplayBubblesScratch.reserve(MAX_DISPLAY_BUBBLES);
            Brackets.reserve(64);
        }
    };

    struct BookSnapshot
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t ChartNumber;
        uint64_t UpdateCounter;
        int64_t LastUpdateUnixMs;
        char Symbol[32];
        double TickSize;
        double LastPrice;
        double Bid;
        double Ask;
        int32_t BidLevels;
        int32_t AskLevels;
        double PositionAvgPrice;
        int32_t PositionQty;
        int32_t LastFillPriceTick;
        int32_t LastFillSide;
        uint32_t LastFillCount;
        DepthLevel Levels[MAX_LEVELS];
    };

    struct BridgeSnapshot
    {
        uint32_t LayoutVersion;
        uint32_t ReservedSequence;
        uint32_t ReservedCommand;
        uint32_t AppEnabled;
        uint32_t SierraEnabled;
        uint32_t SierraGlobalSimulation;
        int64_t AppHeartbeat;
        int64_t SierraHeartbeat;
        int64_t AppUnixMs;
        int64_t SierraUnixMs;
        int64_t LastSierraReadAppHeartbeat;
        uint8_t Reserved[64];
    };

    struct RingHeader
    {
        uint64_t Head;
        uint8_t Pad0[56];
        uint64_t Tail;
        uint8_t Pad1[56];
    };

    struct CommandSlot
    {
        uint64_t CommandId;
        uint32_t Action;
        uint32_t Flags;
        int64_t TargetOrderId;
        double Price;
        double NewPrice;
        int32_t Qty;
        int32_t TargetTicks;
        int64_t ClientQpc;
        int32_t StopTicks;
        uint32_t Consumed;
        uint8_t Reserved[64];
    };

    struct StatusSlot
    {
        uint64_t CommandId;
        uint32_t StatusCode;
        int32_t ErrorCode;
        int64_t SierraOrderId;
        double FillPrice;
        double PositionAvgPrice;
        int32_t PositionQty;
        int32_t WorkingOrderCount;
        int64_t SierraDtMs;
        int64_t ClientQpcEcho;
        char ErrorMsg[56];
        uint8_t Reserved[8];
    };

    struct CommandRing
    {
        RingHeader Header;
        CommandSlot Slots[RING_SLOT_COUNT];
    };

    struct StatusRing
    {
        RingHeader Header;
        StatusSlot Slots[RING_SLOT_COUNT];
    };

    struct WorkingOrdersHeader
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t Count;
        uint64_t UpdateCounter;
        int64_t LastUpdateUnixMs;
        uint32_t ChartNumber;
        uint32_t Reserved28;
        uint8_t Reserved[88];
    };

    struct WorkingOrderSlot
    {
        int64_t OrderId;
        int32_t Side;
        int32_t Qty;
        double Price;
        int32_t BuySellRaw;
        int32_t Flags;
    };

    enum WorkingOrderFlags : int32_t
    {
        WORK_FLAG_ATTACHED = 1,
        WORK_FLAG_LIMIT = 2,
        WORK_FLAG_DOM_BRACKET = 4
    };

    struct WorkingOrdersSnapshot
    {
        WorkingOrdersHeader Header;
        WorkingOrderSlot Orders[MAX_WORKING_ORDERS];
    };

    struct TradeTapeSnapshot
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Enabled;
        uint32_t ChartNumber;
        uint64_t UpdateCounter;
        int64_t LastUpdateUnixMs;
        char Symbol[32];
        double TickSize;
        double LastPrice;
        double Bid;
        double Ask;
        int32_t Count;
        uint32_t NewestTradeSequence;
        uint8_t Reserved[24];
        TradeTapeSlot Trades[MAX_TAPE_TRADES];
    };

    struct DisplayBubbleSnapshot
    {
        uint32_t LayoutVersion;
        uint32_t Sequence;
        uint32_t Count;
        uint32_t Reserved12;
        uint32_t ZoneCount;
        uint8_t Reserved20[108];
        DisplayBubbleSlot Bubbles[MAX_DISPLAY_BUBBLES];
        DisplayZoneSlot Zones[MAX_DISPLAY_ZONES];
    };

    static_assert(sizeof(DepthLevel) == LEVEL_SIZE,
        "Depth level layout must stay 56 bytes.");
    static_assert(sizeof(BookSnapshot) == MAPPING_SIZE,
        "Book snapshot layout must match app protocol.");
    static_assert(sizeof(BridgeSnapshot) == BRIDGE_MAPPING_SIZE,
        "Bridge snapshot layout must stay 128 bytes.");
    static_assert(sizeof(RingHeader) == RING_HEADER_SIZE,
        "Ring header layout must stay 128 bytes.");
    static_assert(sizeof(CommandSlot) == RING_SLOT_SIZE,
        "Command slot layout must stay 128 bytes.");
    static_assert(sizeof(StatusSlot) == RING_SLOT_SIZE,
        "Status slot layout must stay 128 bytes.");
    static_assert(sizeof(CommandRing) == RING_MAPPING_SIZE,
        "Command ring layout must match protocol.");
    static_assert(sizeof(StatusRing) == RING_MAPPING_SIZE,
        "Status ring layout must match protocol.");
    static_assert(sizeof(WorkingOrdersHeader) == WORKING_ORDERS_HEADER_SIZE,
        "Working order header layout must stay 128 bytes.");
    static_assert(sizeof(WorkingOrderSlot) == WORKING_ORDER_SLOT_SIZE,
        "Working order slot layout must stay 32 bytes.");
    static_assert(sizeof(WorkingOrdersSnapshot) == WORKING_ORDERS_MAPPING_SIZE,
        "Working orders snapshot layout must match protocol.");
    static_assert(sizeof(TradeTapeSlot) == TAPE_TRADE_SLOT_SIZE,
        "Tape trade slot layout must stay 64 bytes.");
    static_assert(sizeof(TradeTapeSnapshot) == TAPE_MAPPING_SIZE,
        "Tape snapshot layout must match app protocol.");
    static_assert(sizeof(DisplayBubbleSlot) == DISPLAY_BUBBLE_SLOT_SIZE,
        "Display bubble slot layout must stay 64 bytes.");
    static_assert(sizeof(DisplayZoneSlot) == DISPLAY_ZONE_SLOT_SIZE,
        "Display zone slot layout must stay 72 bytes.");
    static_assert(sizeof(DisplayBubbleSnapshot)
            == DISPLAY_BUBBLES_MAPPING_SIZE,
        "Display bubble snapshot layout must match app protocol.");

    static int64_t CurrentUnixMilliseconds()
    {
        FILETIME ft;
        GetSystemTimeAsFileTime(&ft);
        ULARGE_INTEGER uli;
        uli.LowPart = ft.dwLowDateTime;
        uli.HighPart = ft.dwHighDateTime;
        const uint64_t windowsTicks = uli.QuadPart;
        const uint64_t unixTicks = windowsTicks - 116444736000000000ULL;
        return static_cast<int64_t>(unixTicks / 10000ULL);
    }

    static RuntimeState* EnsureRuntimeState(SCStudyInterfaceRef sc)
    {
        void*& stored = sc.GetPersistentPointer(PERSISTENT_RUNTIME_STATE);
        if (stored == nullptr)
            stored = new RuntimeState();
        return static_cast<RuntimeState*>(stored);
    }

    static void ResetRuntimeState(RuntimeState* state)
    {
        if (state == nullptr)
            return;
        state->LastTimeSalesSequence = 0;
        state->LatestTradeDateTimeMs = 0;
        state->LatestTradeSystemUnixMs = 0;
        state->RecentTrades.clear();
        state->DisplayTrades.clear();
        state->RecentVolumeByTick.clear();
        state->TapeTradesScratch.clear();
        state->DisplayBubblesScratch.clear();
        state->Brackets.clear();
        state->LastPublishedTapeCount = 0;
        state->LastPublishedTapeNewestSequence = 0;
        state->LastPublishedDisplayBubbleCount = 0;
        state->LastPublishedDisplayBubbleNewestSequence = 0;
        state->BracketFillCursorInitialized = 0;
        state->LastBracketFillCount = 0;
    }

    static void DeleteRuntimeState(SCStudyInterfaceRef sc)
    {
        void*& stored = sc.GetPersistentPointer(PERSISTENT_RUNTIME_STATE);
        RuntimeState* state = static_cast<RuntimeState*>(stored);
        if (state != nullptr)
            delete state;
        stored = nullptr;
    }

    static void AddTradeToDisplayTape(RuntimeState* state,
        const RecentTradeRecord& record);
    static void BuildDisplayBubbleSlots(RuntimeState* state,
        std::vector<DisplayBubbleSlot>& out);
    static void PublishDisplayBubbles(SCStudyInterfaceRef sc,
        const std::vector<DisplayBubbleSlot>& bubbles,
        const bool writeBubbleSlots,
        const int priorBubbleCount);

    static int64_t RecentRenderNowMs(const RuntimeState* state)
    {
        if (state == nullptr || state->LatestTradeDateTimeMs <= 0)
            return 0;

        int64_t elapsedMs = CurrentUnixMilliseconds()
            - state->LatestTradeSystemUnixMs;
        if (elapsedMs < 0)
            elapsedMs = 0;
        return state->LatestTradeDateTimeMs + elapsedMs;
    }

    static void AppendBridgeDiskLog(const char* line)
    {
        if (line == nullptr || line[0] == '\0')
            return;

        const int64_t nowMs = CurrentUnixMilliseconds();
        const char* paths[] =
        {
            ORDER_BRIDGE_LOG_PATH,
            ORDER_BRIDGE_ACS_LOG_PATH
        };

        for (const char* path : paths)
        {
            FILE* file = nullptr;
            if (fopen_s(&file, path, "ab") != 0 || file == nullptr)
                continue;
            std::fprintf(file, "%lld %s\r\n",
                static_cast<long long>(nowMs), line);
            std::fclose(file);
        }
    }

    static void AppendTapeAuditLog(SCStudyInterfaceRef sc,
        const RecentTradeRecord& record, const double rawPrice,
        const int32_t rawType)
    {
        (void)sc;
        (void)record;
        (void)rawPrice;
        (void)rawType;
    }

    static void ApplyBridgeTradingSettings(SCStudyInterfaceRef sc)
    {
        sc.AllowMultipleEntriesInSameDirection = 1;
        sc.SupportTradingScaleIn = 1;
        sc.AllowEntryWithWorkingOrders = 1;
        sc.AllowOppositeEntryWithOpposingPositionOrOrders = 1;
        sc.SupportReversals = 1;
        sc.CancelAllOrdersOnEntriesAndReversals = 0;
        sc.CancelAllWorkingOrdersOnExit = 0;
        sc.AllowOnlyOneTradePerBar = 0;
        sc.SupportAttachedOrdersForTrading = 0;
        sc.UseGUIAttachedOrderSetting = 0;
        sc.MaintainTradeStatisticsAndTradesData = 1;
        sc.ReceiveNotificationsForChangesToOrdersPositionsForAnySymbol = 1;
        sc.MaximumPositionAllowed = 100;
        sc.SendOrdersToTradeService = 0;
    }

    static double RoundToTickSize(const double price, const double tickSize);

    static bool ConfigureDirectAttachedOrders(SCStudyInterfaceRef sc,
        const CommandSlot& cmd, s_SCNewOrder& order)
    {
        const bool hasTarget = cmd.TargetTicks > 0;
        const bool hasStop = cmd.StopTicks > 0;
        if (!hasTarget && !hasStop)
            return false;

        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        order.OCOGroup1Quantity = cmd.Qty;

        if (hasTarget)
        {
            order.Target1Offset =
                RoundToTickSize(static_cast<double>(cmd.TargetTicks),
                    tickSize);
            order.AttachedOrderTarget1Type = SCT_ORDERTYPE_LIMIT;
        }
        if (hasStop)
        {
            order.Stop1Offset =
                RoundToTickSize(static_cast<double>(cmd.StopTicks),
                    tickSize);
            order.AttachedOrderStop1Type = SCT_ORDERTYPE_STOP;
        }

        return true;
    }

    static int ResolveBridgeSendToTradeService(SCStudyInterfaceRef sc)
    {
        // Match the proven ChrisStudies_DOM/ScaleIn pattern: when Sierra's
        // global trade simulation is off, ACSIL orders must go to the trade
        // service. When global simulation is on, keep them simulated.
        return sc.GlobalTradeSimulationIsOn ? 0 : 1;
    }

    static void SetBridgeOrderSymbolAndAccount(SCStudyInterfaceRef sc,
        s_SCNewOrder& order)
    {
        order.Symbol = sc.GetTradeSymbol();
        if (!sc.GlobalTradeSimulationIsOn
            && !sc.SelectedTradeAccount.IsEmpty())
        {
            order.TradeAccount = sc.SelectedTradeAccount;
        }
    }

    static void CopyPublishedSymbol(SCStudyInterfaceRef sc, char* dest,
        const size_t destSize)
    {
        if (dest == nullptr || destSize == 0)
            return;

        std::memset(dest, 0, destSize);
        const SCString& tradeSymbol = sc.GetTradeSymbol();
        const char* symbol = tradeSymbol.GetChars();
        if (symbol == nullptr || symbol[0] == '\0')
            symbol = sc.Symbol.GetChars();
        if (symbol != nullptr)
        {
            std::strncpy(dest, symbol, destSize - 1);
            dest[destSize - 1] = '\0';
        }
    }

    static bool HasMarketDataChannelSuffix(SCStudyInterfaceRef sc)
    {
        const SCString suffix =
            sc.Input[INPUT_MARKET_DATA_CHANNEL_SUFFIX].GetString();
        const char* raw = suffix.GetChars();
        return raw != nullptr && raw[0] != '\0';
    }

    static void BuildMarketDataMappingName(SCStudyInterfaceRef sc,
        const char* baseName, char* dest, const size_t destSize)
    {
        if (dest == nullptr || destSize == 0)
            return;

        std::snprintf(dest, destSize, "%s", baseName);
        const SCString suffix =
            sc.Input[INPUT_MARKET_DATA_CHANNEL_SUFFIX].GetString();
        const char* raw = suffix.GetChars();
        if (raw == nullptr || raw[0] == '\0')
            return;

        char clean[32] = {};
        int write = 0;
        for (int read = 0; raw[read] != '\0'
            && write < static_cast<int>(sizeof(clean)) - 1; ++read)
        {
            char c = raw[read];
            if (c >= 'a' && c <= 'z')
                c = static_cast<char>(c - 'a' + 'A');
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                clean[write++] = c;
            else if (c == '_' && write > 0)
                clean[write++] = c;
        }

        while (write > 0 && clean[write - 1] == '_')
            clean[--write] = '\0';
        if (write <= 0)
            return;

        std::snprintf(dest, destSize, "%s_%s", baseName, clean);
    }

    static bool PriceNearReference(const double price, const double reference)
    {
        if (price <= 0.0 || reference <= 0.0)
            return false;
        return price >= reference / 3.0 && price <= reference * 3.0;
    }

    static double NormalizeTimeSalesPrice(SCStudyInterfaceRef sc,
        const double rawPrice, const double priceDivisor,
        const double reference)
    {
        if (rawPrice <= 0.0)
            return rawPrice;

        if (reference <= 0.0)
            return priceDivisor > 1.0 ? rawPrice / priceDivisor : rawPrice;

        double bestPrice = rawPrice;
        double bestDistance = PriceNearReference(rawPrice, reference)
            ? std::fabs(rawPrice - reference) : 1.0e100;

        const double multiplier = sc.RealTimePriceMultiplier != 0.0f
            ? static_cast<double>(sc.RealTimePriceMultiplier) : 1.0;
        const double multiplied = rawPrice * multiplier;
        if (multiplier != 1.0 && PriceNearReference(multiplied, reference))
        {
            const double distance = std::fabs(multiplied - reference);
            if (distance < bestDistance)
            {
                bestPrice = multiplied;
                bestDistance = distance;
            }
        }

        if (priceDivisor > 1.0)
        {
            const double divided = rawPrice / priceDivisor;
            if (PriceNearReference(divided, reference))
            {
                const double distance = std::fabs(divided - reference);
                if (distance < bestDistance)
                {
                    bestPrice = divided;
                    bestDistance = distance;
                }
            }
        }

        return bestDistance < 1.0e99 ? bestPrice : rawPrice;
    }

    static int64_t PriceToTick(const double price, const double tickSize)
    {
        if (tickSize <= 0.0)
            return 0;
        return static_cast<int64_t>(std::floor(price / tickSize + 0.5));
    }

    static int RoundedQuantity(const double quantity)
    {
        if (quantity <= 0.0)
            return 0;
        return static_cast<int>(std::floor(quantity + 0.5));
    }

    static double RoundToTickSize(const double price, const double tickSize)
    {
        if (tickSize <= 0.0)
            return price;
        return static_cast<double>(PriceToTick(price, tickSize)) * tickSize;
    }

    static bool StringsEqual(const char* a, const char* b)
    {
        if (a == nullptr)
            a = "";
        if (b == nullptr)
            b = "";
        return std::strcmp(a, b) == 0;
    }

    static bool StartsWith(const SCString& value, const char* prefix)
    {
        const char* text = value.GetChars();
        return text != nullptr && prefix != nullptr
            && std::strncmp(text, prefix, std::strlen(prefix)) == 0;
    }

    static bool IsDomBracketOrder(const s_SCTradeOrder& order)
    {
        return StartsWith(order.TextTag, BRACKET_TAG_PREFIX);
    }

    static bool FillMatchesCurrentChart(const s_SCOrderFillData& fill,
        SCStudyInterfaceRef sc)
    {
        if (fill.BuySell != BSE_BUY && fill.BuySell != BSE_SELL)
            return false;
        if (fill.FillPrice <= 0.0)
            return false;
        if (!sc.SelectedTradeAccount.IsEmpty()
            && !fill.TradeAccount.IsEmpty()
            && fill.TradeAccount != sc.SelectedTradeAccount)
        {
            return false;
        }

        const char* fillSymbol = fill.Symbol.GetChars();
        if (fillSymbol == nullptr || fillSymbol[0] == '\0')
            return true;

        const SCString& tradeSymbol = sc.GetTradeSymbol();
        return StringsEqual(fillSymbol, tradeSymbol.GetChars())
            || StringsEqual(fillSymbol, sc.Symbol.GetChars())
            || StringsEqual(fillSymbol,
                sc.TradeAndCurrentQuoteSymbol.GetChars());
    }

    static void PublishLastFillMarker(SCStudyInterfaceRef sc,
        BookSnapshot* shared)
    {
        if (shared == nullptr)
            return;

        shared->LastFillPriceTick = 0;
        shared->LastFillSide = 0;
        const int fillCount = sc.GetOrderFillArraySize();
        shared->LastFillCount = fillCount > 0
            ? static_cast<uint32_t>(fillCount) : 0U;

        for (int fillIndex = fillCount - 1; fillIndex >= 0; --fillIndex)
        {
            s_SCOrderFillData fill;
            fill.Clear();
            if (sc.GetOrderFillEntry(static_cast<unsigned int>(fillIndex),
                    fill) == 0)
            {
                continue;
            }
            if (!FillMatchesCurrentChart(fill, sc))
                continue;

            const int64_t priceTick = PriceToTick(fill.FillPrice,
                shared->TickSize);
            if (priceTick <= 0 || priceTick > 2147483647LL)
                continue;

            shared->LastFillPriceTick =
                static_cast<int32_t>(priceTick);
            shared->LastFillSide =
                fill.BuySell == BSE_BUY ? 1 : -1;
            return;
        }
    }

    static int RowIndexForPriceTick(const int64_t centerTick,
        const int64_t priceTick)
    {
        const int64_t index =
            centerTick + MAX_LEVELS / 2 - priceTick;
        if (index < 0 || index >= MAX_LEVELS)
            return -1;
        return static_cast<int>(index);
    }

    static void AddDepthQuantityToRows(DepthLevel* rows,
        const int64_t centerTick, const int64_t priceTick,
        const bool isAsk, const double qty)
    {
        if (rows == nullptr || qty <= 0.0)
            return;

        const int index = RowIndexForPriceTick(centerTick, priceTick);
        if (index < 0)
            return;

        if (isAsk)
            rows[index].AskQty += qty;
        else
            rows[index].BidQty += qty;
    }

    static void InsertMboOrderQty(double* orderQty, const double qty)
    {
        if (orderQty == nullptr || qty <= 0.0)
            return;

        for (int i = 0; i < MBO_TAGS_PER_SIDE; ++i)
        {
            if (qty <= orderQty[i])
                continue;

            for (int j = MBO_TAGS_PER_SIDE - 1; j > i; --j)
                orderQty[j] = orderQty[j - 1];
            orderQty[i] = qty;
            return;
        }
    }

    static void AddMboOrderToRows(DepthLevel* rows,
        const int64_t centerTick, const int64_t priceTick,
        const bool isAsk, const double qty)
    {
        if (rows == nullptr || qty <= 0.0)
            return;

        const int index = RowIndexForPriceTick(centerTick, priceTick);
        if (index < 0)
            return;

        if (isAsk)
            InsertMboOrderQty(rows[index].AskMboQty, qty);
        else
            InsertMboOrderQty(rows[index].BidMboQty, qty);
    }

    static void ScanMboOrdersAtPrice(SCStudyInterfaceRef sc,
        DepthLevel* rows, const int64_t centerTick,
        const int64_t priceTick, const bool isAsk)
    {
        if (rows == nullptr)
            return;

        n_ACSIL::s_MarketOrderData orders[MBO_ORDER_SCAN_CAP];
        const int priceInTicks = static_cast<int>(priceTick);
        const int count = isAsk
            ? sc.GetAskMarketLimitOrdersForPrice(priceInTicks,
                MBO_ORDER_SCAN_CAP, orders)
            : sc.GetBidMarketLimitOrdersForPrice(priceInTicks,
                MBO_ORDER_SCAN_CAP, orders);
        if (count <= 0)
            return;

        for (int orderIndex = 0; orderIndex < count; ++orderIndex)
        {
            const int qty = static_cast<int>(
                orders[orderIndex].OrderQuantity);
            if (qty < MBO_MIN_ORDER_QTY)
                continue;

            AddMboOrderToRows(rows, centerTick, priceTick, isAsk,
                static_cast<double>(qty));
        }
    }

    static void AddRecentTradeToBuckets(RuntimeState* state,
        const RecentTradeRecord& record)
    {
        if (state == nullptr || record.Volume <= 0.0)
            return;

        RecentVolumeBucket& bucket =
            state->RecentVolumeByTick[record.PriceTick];
        if (record.IsAsk)
            bucket.AskVolume += record.Volume;
        else
            bucket.BidVolume += record.Volume;
    }

    static void RemoveRecentTradeFromBuckets(RuntimeState* state,
        const RecentTradeRecord& record)
    {
        if (state == nullptr || record.Volume <= 0.0)
            return;

        std::unordered_map<int64_t, RecentVolumeBucket>::iterator it =
            state->RecentVolumeByTick.find(record.PriceTick);
        if (it == state->RecentVolumeByTick.end())
            return;

        RecentVolumeBucket& bucket = it->second;
        if (record.IsAsk)
            bucket.AskVolume -= record.Volume;
        else
            bucket.BidVolume -= record.Volume;

        if (bucket.AskVolume < 0.000001)
            bucket.AskVolume = 0.0;
        if (bucket.BidVolume < 0.000001)
            bucket.BidVolume = 0.0;
        if (bucket.AskVolume <= 0.0 && bucket.BidVolume <= 0.0)
            state->RecentVolumeByTick.erase(it);
    }

    static void AddRecentBucketsToRows(RuntimeState* state,
        DepthLevel* rows, const int64_t centerTick)
    {
        if (state == nullptr || rows == nullptr)
            return;

        for (std::unordered_map<int64_t, RecentVolumeBucket>::const_iterator it =
                state->RecentVolumeByTick.begin();
            it != state->RecentVolumeByTick.end(); ++it)
        {
            const int index = RowIndexForPriceTick(centerTick, it->first);
            if (index < 0)
                continue;

            if (it->second.BidVolume > 0.0)
                rows[index].RecentBidQty += it->second.BidVolume;
            if (it->second.AskVolume > 0.0)
                rows[index].RecentAskQty += it->second.AskVolume;
        }
    }

    static bool AddNativeRecentVolumesToRows(SCStudyInterfaceRef sc,
        DepthLevel* rows)
    {
        if (rows == nullptr
            || sc.GetRecentBidVolumeAtPrice == nullptr
            || sc.GetRecentAskVolumeAtPrice == nullptr)
        {
            return false;
        }

        for (int i = 0; i < MAX_LEVELS; ++i)
        {
            DepthLevel& row = rows[i];
            if (row.Price <= 0.0)
                continue;

            const float price = static_cast<float>(row.Price);
            const uint32_t recentBid =
                sc.GetRecentBidVolumeAtPrice(price);
            const uint32_t recentAsk =
                sc.GetRecentAskVolumeAtPrice(price);
            if (recentBid > 0)
                row.RecentBidQty += static_cast<double>(recentBid);
            if (recentAsk > 0)
                row.RecentAskQty += static_cast<double>(recentAsk);
        }

        return true;
    }

    static void BuildRecentTradeVolumeAndTape(SCStudyInterfaceRef sc,
        RuntimeState* state,
        DepthLevel* rows, const int64_t centerTick,
        std::vector<TradeTapeSlot>& tapeTrades)
    {
        tapeTrades.clear();
        if (state == nullptr)
            return;

        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        int decimalDigits = sc.BaseGraphValueFormat;
        if (decimalDigits < 0)
            decimalDigits = 0;
        if (decimalDigits > 8)
            decimalDigits = 8;

        double priceDivisor = 1.0;
        for (int d = 0; d < decimalDigits; ++d)
            priceDivisor *= 10.0;

        const double priceReference = (sc.Bid > 0.0f && sc.Ask > 0.0f)
            ? (static_cast<double>(sc.Bid) + static_cast<double>(sc.Ask)) * 0.5
            : 0.0;

        c_SCTimeAndSalesArray timeSales;
        sc.GetTimeAndSales(timeSales);
        const int tsSize = timeSales.Size();
        if (tsSize > 0)
        {
            timeSales.ValidateAndCorrectPriorSequenceNumber(
                state->LastTimeSalesSequence);

            int startIndex = 0;
            if (state->LastTimeSalesSequence != 0)
            {
                startIndex = static_cast<int>(
                    timeSales.GetRecordIndexAtGreaterThanSequenceNumber(
                        state->LastTimeSalesSequence));
                if (startIndex < 0 || startIndex >= tsSize)
                    startIndex = tsSize;
            }
            else
            {
                startIndex = (std::max)(0, tsSize - RECENT_TRADE_SCAN_CAP);
            }

            startIndex = (std::max)(startIndex,
                (std::max)(0, tsSize - RECENT_TRADE_SCAN_CAP));

            uint32_t maxSeqSeen = state->LastTimeSalesSequence;
            for (int i = startIndex; i < tsSize; ++i)
            {
                const s_TimeAndSales& r = timeSales[i];
                if (r.Sequence <= state->LastTimeSalesSequence)
                    continue;
                if (r.Sequence > maxSeqSeen)
                    maxSeqSeen = r.Sequence;

                if (r.Type != SC_TS_BID && r.Type != SC_TS_ASK)
                    continue;

                const double qty = static_cast<double>(r.Volume);
                if (qty <= 0.0)
                    continue;

                const double price = NormalizeTimeSalesPrice(sc,
                    static_cast<double>(r.Price), priceDivisor,
                    priceReference);
                if (price <= 0.0)
                    continue;

                RecentTradeRecord record;
                record.Sequence = r.Sequence;
                record.PriceTick = PriceToTick(price, tickSize);
                record.Price =
                    static_cast<double>(record.PriceTick) * tickSize;
                record.Volume = qty;
                record.IsAsk = r.Type == SC_TS_ASK;
                record.DateTimeMs = static_cast<int64_t>(
                    r.DateTime.GetAsDouble() * 86400000.0);
                record.NumberOfTrades =
                    static_cast<uint32_t>(r.NumberOfTrades);
                record.Unbundled =
                    static_cast<int32_t>(r.UnbundledTradeIndicator);
                state->RecentTrades.push_back(record);
                AppendTapeAuditLog(sc, record, static_cast<double>(r.Price),
                    static_cast<int32_t>(r.Type));
                AddRecentTradeToBuckets(state, record);
                AddTradeToDisplayTape(state, record);
                if (record.DateTimeMs >= state->LatestTradeDateTimeMs)
                {
                    state->LatestTradeDateTimeMs = record.DateTimeMs;
                    state->LatestTradeSystemUnixMs =
                        CurrentUnixMilliseconds();
                }
            }

            state->LastTimeSalesSequence = maxSeqSeen;
        }

        const int64_t renderNowMs = RecentRenderNowMs(state);
        const int64_t cutoffMs = renderNowMs > 0
            ? renderNowMs - RECENT_TRADE_WINDOW_MS : 0;
        while (!state->RecentTrades.empty()
            && ((cutoffMs > 0
                    && state->RecentTrades.front().DateTimeMs < cutoffMs)
                || state->RecentTrades.size()
                    > static_cast<size_t>(RECENT_TRADE_SCAN_CAP)))
        {
            RemoveRecentTradeFromBuckets(state, state->RecentTrades.front());
            state->RecentTrades.pop_front();
        }

        const int64_t displayCutoffMs = renderNowMs > 0
            ? renderNowMs - DISPLAY_TRADE_WINDOW_MS : 0;
        while (!state->DisplayTrades.empty()
            && ((displayCutoffMs > 0
                    && state->DisplayTrades.front().DateTimeMs
                        < displayCutoffMs)
                || state->DisplayTrades.size()
                    > static_cast<size_t>(MAX_DISPLAY_BUBBLES * 2)))
        {
            state->DisplayTrades.pop_front();
        }

        AddRecentBucketsToRows(state, rows, centerTick);

        for (std::deque<RecentTradeRecord>::const_reverse_iterator it =
            state->RecentTrades.rbegin();
            it != state->RecentTrades.rend()
                && static_cast<int>(tapeTrades.size()) < MAX_TAPE_TRADES;
            ++it)
        {
            TradeTapeSlot slot;
            std::memset(&slot, 0, sizeof(slot));
            slot.Sequence = it->Sequence;
            slot.Side = it->IsAsk ? 1 : -1;
            slot.Price = it->Price;
            slot.Volume = it->Volume;
            slot.DateTimeMs = it->DateTimeMs;
            slot.NumberOfTrades = it->NumberOfTrades;
            slot.Unbundled = it->Unbundled;
            tapeTrades.push_back(slot);
        }
    }

    static BookSnapshot* EnsureMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_MAPPING_VIEW);
        if (storedView != nullptr)
            return static_cast<BookSnapshot*>(storedView);

        char mappingName[128];
        BuildMarketDataMappingName(sc, MAPPING_NAME, mappingName,
            sizeof(mappingName));
        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, MAPPING_SIZE, mappingName);
        if (hMap == nullptr)
            return nullptr;

        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        std::memset(view, 0, MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_MAPPING_HANDLE, hMap);
        storedView = view;
        return static_cast<BookSnapshot*>(view);
    }

    static BridgeSnapshot* EnsureBridgeMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_BRIDGE_VIEW);
        if (storedView != nullptr)
            return static_cast<BridgeSnapshot*>(storedView);

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, BRIDGE_MAPPING_SIZE, BRIDGE_MAPPING_NAME);
        if (hMap == nullptr)
            return nullptr;

        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            BRIDGE_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        std::memset(view, 0, BRIDGE_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_BRIDGE_HANDLE, hMap);
        storedView = view;
        return static_cast<BridgeSnapshot*>(view);
    }

    static CommandRing* EnsureCommandMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_COMMAND_VIEW);
        if (storedView != nullptr)
            return static_cast<CommandRing*>(storedView);

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, RING_MAPPING_SIZE, COMMAND_MAPPING_NAME);
        if (hMap == nullptr)
            return nullptr;

        const bool alreadyExists = GetLastError() == ERROR_ALREADY_EXISTS;
        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            RING_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        if (!alreadyExists)
            std::memset(view, 0, RING_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_COMMAND_HANDLE, hMap);
        storedView = view;
        return static_cast<CommandRing*>(view);
    }

    static StatusRing* EnsureStatusMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_STATUS_VIEW);
        if (storedView != nullptr)
            return static_cast<StatusRing*>(storedView);

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, RING_MAPPING_SIZE, STATUS_MAPPING_NAME);
        if (hMap == nullptr)
            return nullptr;

        const bool alreadyExists = GetLastError() == ERROR_ALREADY_EXISTS;
        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            RING_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        if (!alreadyExists)
            std::memset(view, 0, RING_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_STATUS_HANDLE, hMap);
        storedView = view;
        return static_cast<StatusRing*>(view);
    }

    static WorkingOrdersSnapshot* EnsureWorkingOrdersMapping(
        SCStudyInterfaceRef sc)
    {
        void*& storedView =
            sc.GetPersistentPointer(PERSISTENT_WORKING_ORDERS_VIEW);
        if (storedView != nullptr)
            return static_cast<WorkingOrdersSnapshot*>(storedView);

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, WORKING_ORDERS_MAPPING_SIZE,
            WORKING_ORDERS_MAPPING_NAME);
        if (hMap == nullptr)
            return nullptr;

        const bool alreadyExists = GetLastError() == ERROR_ALREADY_EXISTS;
        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            WORKING_ORDERS_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        if (!alreadyExists)
            std::memset(view, 0, WORKING_ORDERS_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_WORKING_ORDERS_HANDLE, hMap);
        storedView = view;
        return static_cast<WorkingOrdersSnapshot*>(view);
    }

    static TradeTapeSnapshot* EnsureTapeMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_TAPE_VIEW);
        if (storedView != nullptr)
            return static_cast<TradeTapeSnapshot*>(storedView);

        char mappingName[128];
        BuildMarketDataMappingName(sc, TAPE_MAPPING_NAME, mappingName,
            sizeof(mappingName));
        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, TAPE_MAPPING_SIZE, mappingName);
        if (hMap == nullptr)
            return nullptr;

        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            TAPE_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        std::memset(view, 0, TAPE_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_TAPE_HANDLE, hMap);
        storedView = view;
        return static_cast<TradeTapeSnapshot*>(view);
    }

    static DisplayBubbleSnapshot* EnsureDisplayBubblesMapping(
        SCStudyInterfaceRef sc)
    {
        void*& storedView =
            sc.GetPersistentPointer(PERSISTENT_DISPLAY_BUBBLES_VIEW);
        if (storedView != nullptr)
            return static_cast<DisplayBubbleSnapshot*>(storedView);

        char mappingName[128];
        BuildMarketDataMappingName(sc, DISPLAY_BUBBLES_MAPPING_NAME,
            mappingName, sizeof(mappingName));
        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, DISPLAY_BUBBLES_MAPPING_SIZE,
            mappingName);
        if (hMap == nullptr)
            return nullptr;

        void* view = MapViewOfFile(hMap, FILE_MAP_ALL_ACCESS, 0, 0,
            DISPLAY_BUBBLES_MAPPING_SIZE);
        if (view == nullptr)
        {
            CloseHandle(hMap);
            return nullptr;
        }

        std::memset(view, 0, DISPLAY_BUBBLES_MAPPING_SIZE);
        sc.SetPersistentPointer(PERSISTENT_DISPLAY_BUBBLES_HANDLE, hMap);
        storedView = view;
        return static_cast<DisplayBubbleSnapshot*>(view);
    }

    static void CloseMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_MAPPING_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_MAPPING_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseBridgeMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_BRIDGE_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_BRIDGE_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseCommandMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_COMMAND_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_COMMAND_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseStatusMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_STATUS_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_STATUS_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseWorkingOrdersMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView =
            sc.GetPersistentPointer(PERSISTENT_WORKING_ORDERS_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_WORKING_ORDERS_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseTapeMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView = sc.GetPersistentPointer(PERSISTENT_TAPE_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle = sc.GetPersistentPointer(PERSISTENT_TAPE_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void CloseDisplayBubblesMapping(SCStudyInterfaceRef sc)
    {
        void*& storedView =
            sc.GetPersistentPointer(PERSISTENT_DISPLAY_BUBBLES_VIEW);
        if (storedView != nullptr)
        {
            UnmapViewOfFile(storedView);
            storedView = nullptr;
        }

        void*& storedHandle =
            sc.GetPersistentPointer(PERSISTENT_DISPLAY_BUBBLES_HANDLE);
        if (storedHandle != nullptr)
        {
            CloseHandle(static_cast<HANDLE>(storedHandle));
            storedHandle = nullptr;
        }
    }

    static void AddTradeToDisplayTape(RuntimeState* state,
        const RecentTradeRecord& record)
    {
        if (state == nullptr)
            return;

        state->DisplayTrades.push_back(record);
        const int64_t cutoffMs = record.DateTimeMs - DISPLAY_TRADE_WINDOW_MS;
        while (!state->DisplayTrades.empty()
            && (state->DisplayTrades.front().DateTimeMs < cutoffMs
                || state->DisplayTrades.size()
                    > static_cast<size_t>(MAX_DISPLAY_BUBBLES * 2)))
        {
            state->DisplayTrades.pop_front();
        }
    }

    static bool SameDisplayBubblePrice(const DisplayBubbleSlot& bubble,
        const RecentTradeRecord& record)
    {
        return bubble.Sequence != 0
            && std::fabs(bubble.Price - record.Price) < 0.0000001;
    }

    static bool CanMergeDisplaySummary(const RecentTradeRecord& prior,
        const RecentTradeRecord& record)
    {
        return prior.IsAsk == record.IsAsk
            && std::fabs(prior.Price - record.Price) < 0.0000001;
    }

    static void MergeDisplaySummary(RecentTradeRecord& prior,
        const RecentTradeRecord& record)
    {
        const double volume = prior.Volume + record.Volume;
        if (volume > 0.0)
        {
            prior.Price = (prior.Price * prior.Volume
                + record.Price * record.Volume) / volume;
            prior.PriceTick = record.PriceTick;
        }

        prior.Volume = volume;
        prior.NumberOfTrades +=
            (std::max)(1U, record.NumberOfTrades);
        prior.Sequence = record.Sequence;
        prior.DateTimeMs = record.DateTimeMs;
        prior.Unbundled = record.Unbundled;
    }

    static void AppendDisplayRecord(std::vector<DisplayBubbleSlot>& out,
        const RecentTradeRecord& record, int& columnIndex,
        int64_t& lastColumnDateTimeMs, int& lastColumnSide)
    {
        if (record.Sequence == 0 || record.Price <= 0.0
            || record.Volume <= 0.0)
        {
            return;
        }

        const int side = record.IsAsk ? 1 : -1;
        if (!out.empty())
        {
            DisplayBubbleSlot& prior = out.back();
            if (prior.Side == side && SameDisplayBubblePrice(prior, record))
            {
                prior.Volume += record.Volume;
                prior.TradeCount += static_cast<int32_t>(
                    (std::max)(1U, record.NumberOfTrades));
                prior.LastSerial = static_cast<int32_t>(
                    (std::min)(record.Sequence,
                        static_cast<uint32_t>(0x7fffffff)));
                prior.Sequence = record.Sequence;
                prior.DateTimeMs = record.DateTimeMs;
                lastColumnDateTimeMs = record.DateTimeMs;
                lastColumnSide = side;
                return;
            }
        }

        const bool sameBurst = lastColumnSide == side
            && lastColumnDateTimeMs > 0
            && record.DateTimeMs >= lastColumnDateTimeMs
            && record.DateTimeMs - lastColumnDateTimeMs
                <= DISPLAY_FLOW_STACK_MS;
        if (!sameBurst)
            ++columnIndex;

        if (static_cast<int>(out.size()) >= MAX_DISPLAY_BUBBLES)
            out.erase(out.begin());

        DisplayBubbleSlot slot;
        std::memset(&slot, 0, sizeof(slot));
        slot.Sequence = record.Sequence;
        slot.Side = side;
        slot.Price = record.Price;
        slot.Volume = record.Volume;
        slot.DateTimeMs = record.DateTimeMs;
        slot.TradeCount = static_cast<int32_t>(
            (std::max)(1U, record.NumberOfTrades));
        const int32_t serial = static_cast<int32_t>(
            (std::min)(record.Sequence,
                static_cast<uint32_t>(0x7fffffff)));
        slot.FirstSerial = serial;
        slot.LastSerial = serial;
        slot.ColumnIndex = columnIndex;
        out.push_back(slot);

        lastColumnDateTimeMs = record.DateTimeMs;
        lastColumnSide = side;
    }

    static void BuildDisplayBubbleSlots(RuntimeState* state,
        std::vector<DisplayBubbleSlot>& out)
    {
        out.clear();
        if (state == nullptr || state->DisplayTrades.empty())
            return;

        int columnIndex = -1;
        int64_t lastColumnDateTimeMs = 0;
        int lastColumnSide = 0;
        RecentTradeRecord originalSummary;
        std::memset(&originalSummary, 0, sizeof(originalSummary));
        bool originalSummaryActive = false;

        for (std::deque<RecentTradeRecord>::const_iterator it =
                state->DisplayTrades.begin();
            it != state->DisplayTrades.end(); ++it)
        {
            const RecentTradeRecord& record = *it;
            if (record.Sequence == 0 || record.Price <= 0.0
                || record.Volume <= 0.0)
            {
                continue;
            }

            if (record.Unbundled == 1)
            {
                if (originalSummaryActive)
                    AppendDisplayRecord(out, originalSummary, columnIndex,
                        lastColumnDateTimeMs, lastColumnSide);

                originalSummary = record;
                if (originalSummary.NumberOfTrades == 0)
                    originalSummary.NumberOfTrades = 1;
                originalSummaryActive = true;
                continue;
            }

            if (record.Unbundled == 2)
            {
                if (originalSummaryActive
                    && CanMergeDisplaySummary(originalSummary, record))
                {
                    MergeDisplaySummary(originalSummary, record);
                    AppendDisplayRecord(out, originalSummary, columnIndex,
                        lastColumnDateTimeMs, lastColumnSide);
                    originalSummaryActive = false;
                    continue;
                }

                if (originalSummaryActive)
                {
                    AppendDisplayRecord(out, originalSummary, columnIndex,
                        lastColumnDateTimeMs, lastColumnSide);
                    originalSummaryActive = false;
                }

                AppendDisplayRecord(out, record, columnIndex,
                    lastColumnDateTimeMs, lastColumnSide);
                continue;
            }

            if (originalSummaryActive)
            {
                if (CanMergeDisplaySummary(originalSummary, record))
                {
                    MergeDisplaySummary(originalSummary, record);
                    continue;
                }

                AppendDisplayRecord(out, originalSummary, columnIndex,
                    lastColumnDateTimeMs, lastColumnSide);
                originalSummaryActive = false;
            }

            AppendDisplayRecord(out, record, columnIndex,
                lastColumnDateTimeMs, lastColumnSide);
        }

        if (originalSummaryActive)
            AppendDisplayRecord(out, originalSummary, columnIndex,
                lastColumnDateTimeMs, lastColumnSide);

        const int firstColumn = out.empty() ? 0 : out.front().ColumnIndex;
        for (size_t i = 0; i < out.size(); ++i)
            out[i].ColumnIndex -= firstColumn;
    }

    static void PublishDisplayBubbles(SCStudyInterfaceRef sc,
        const std::vector<DisplayBubbleSlot>& bubbles,
        const bool writeBubbleSlots,
        const int priorBubbleCount)
    {
        DisplayBubbleSnapshot* shared = EnsureDisplayBubblesMapping(sc);
        if (shared == nullptr)
            return;

        uint32_t seq = shared->Sequence + 1;
        if ((seq & 1U) == 0)
            ++seq;
        shared->Sequence = seq;
        MemoryBarrier();

        shared->LayoutVersion = DISPLAY_BUBBLES_LAYOUT_VERSION;
        const int count = static_cast<int>((std::min)(
            bubbles.size(), static_cast<size_t>(MAX_DISPLAY_BUBBLES)));
        shared->Count = static_cast<uint32_t>(count);
        shared->ZoneCount = 0;
        if (writeBubbleSlots)
        {
            for (int i = 0; i < count; ++i)
                shared->Bubbles[i] = bubbles[i];
            const int clearEnd = (std::min)(priorBubbleCount,
                MAX_DISPLAY_BUBBLES);
            for (int i = count; i < clearEnd; ++i)
                shared->Bubbles[i].Sequence = 0;
            for (int i = 0; i < MAX_DISPLAY_ZONES; ++i)
                shared->Zones[i].ZoneType = 0;
        }

        MemoryBarrier();
        shared->Sequence = seq + 1;
    }

    static void PublishTradeTape(SCStudyInterfaceRef sc,
        const std::vector<TradeTapeSlot>& tapeTrades,
        const double tickSize, const double lastPrice,
        const double bid, const double ask,
        const bool writeTradeSlots, const int priorTradeCount)
    {
        TradeTapeSnapshot* shared = EnsureTapeMapping(sc);
        if (shared == nullptr)
            return;

        uint32_t seq = shared->Sequence + 1;
        if ((seq & 1U) == 0)
            ++seq;
        shared->Sequence = seq;
        MemoryBarrier();

        shared->LayoutVersion = TAPE_LAYOUT_VERSION;
        shared->Enabled = 1;
        shared->ChartNumber = static_cast<uint32_t>(sc.ChartNumber);
        ++shared->UpdateCounter;
        shared->LastUpdateUnixMs = CurrentUnixMilliseconds();
        CopyPublishedSymbol(sc, shared->Symbol, sizeof(shared->Symbol));
        shared->TickSize = tickSize;
        shared->LastPrice = lastPrice;
        shared->Bid = bid;
        shared->Ask = ask;

        const int count = static_cast<int>((std::min)(
            tapeTrades.size(), static_cast<size_t>(MAX_TAPE_TRADES)));
        shared->Count = count;
        shared->NewestTradeSequence =
            count > 0 ? tapeTrades[0].Sequence : 0;
        if (writeTradeSlots)
        {
            for (int i = 0; i < count; ++i)
                shared->Trades[i] = tapeTrades[i];

            const int clearEnd = (std::min)(priorTradeCount,
                MAX_TAPE_TRADES);
            for (int i = count; i < clearEnd; ++i)
                shared->Trades[i].Sequence = 0;
        }

        MemoryBarrier();
        shared->Sequence = seq + 1;
    }

    static void PublishStatus(StatusRing* statusRing, const CommandSlot& cmd,
        const uint32_t statusCode, const int errorCode,
        const int64_t orderId, const double price,
        const char* message)
    {
        if (statusRing == nullptr || cmd.CommandId == 0)
            return;

        uint64_t head = statusRing->Header.Head;
        uint64_t tail = statusRing->Header.Tail;
        if (head - tail >= static_cast<uint64_t>(RING_SLOT_COUNT))
        {
            statusRing->Header.Tail = head - RING_SLOT_COUNT + 1;
            tail = statusRing->Header.Tail;
        }

        StatusSlot& slot = statusRing->Slots[head & RING_SLOT_MASK];
        std::memset(&slot, 0, sizeof(slot));
        slot.CommandId = cmd.CommandId;
        slot.StatusCode = statusCode;
        slot.ErrorCode = errorCode;
        slot.SierraOrderId = orderId;
        slot.FillPrice = price;
        slot.SierraDtMs = CurrentUnixMilliseconds();
        slot.ClientQpcEcho = cmd.ClientQpc;
        if (message != nullptr)
        {
            std::strncpy(slot.ErrorMsg, message, sizeof(slot.ErrorMsg) - 1);
            slot.ErrorMsg[sizeof(slot.ErrorMsg) - 1] = '\0';
        }

        MemoryBarrier();
        statusRing->Header.Head = head + 1;
    }

    static void LogBridgeOrderResult(SCStudyInterfaceRef sc,
        const CommandSlot& cmd, const char* action, const int qty,
        const double price, const double rc, const int64_t orderId,
        const char* note)
    {
        const int rcInt = static_cast<int>(rc);
        const char* errorText = rcInt <= 0
            ? sc.GetTradingErrorTextMessage(rcInt) : "";
        const SCString tradeSymbol = sc.GetTradeSymbol();
        SCString line;
        line.Format("DOMSTATS %s ORDER_RESULT cmd=%llu action=%s "
            "rawAction=%u qty=%d price=%.4f rc=%.2f orderId=%lld "
            "note=%s errText=\"%s\" globalSim=%d sendToService=%d "
            "auto=%d chartAuto=%d account=\"%s\" chartSymbol=\"%s\" "
            "tradeSymbol=\"%s\" bid=%.4f ask=%.4f targetTicks=%d "
            "stopTicks=%d flags=%u",
            BUILD,
            static_cast<unsigned long long>(cmd.CommandId),
            action != nullptr ? action : "",
            cmd.Action,
            qty,
            price,
            rc,
            static_cast<long long>(orderId),
            note != nullptr ? note : "",
            errorText != nullptr ? errorText : "",
            sc.GlobalTradeSimulationIsOn ? 1 : 0,
            sc.SendOrdersToTradeService,
            sc.IsAutoTradingEnabled,
            sc.IsAutoTradingOptionEnabledForChart,
            sc.SelectedTradeAccount.GetChars(),
            sc.Symbol.GetChars(),
            tradeSymbol.GetChars(),
            static_cast<double>(sc.Bid),
            static_cast<double>(sc.Ask),
            cmd.TargetTicks,
            cmd.StopTicks,
            cmd.Flags);
        sc.AddMessageToLog(line, 0);
        AppendBridgeDiskLog(line.GetChars());
    }

    static void LogBracketEvent(SCStudyInterfaceRef sc, const char* eventName,
        const TrackedBracket& bracket, const char* note)
    {
        SCString line;
        line.Format("DOMSTATS %s BRACKET event=%s parent=%lld side=%d "
            "qty=%d filled=%d remaining=%d entry=%.4f targetPts=%d "
            "stopPts=%d targetOrder=%lld stopOrder=%lld complete=%d "
            "note=%s globalSim=%d sendToService=%d",
            BUILD,
            eventName != nullptr ? eventName : "",
            static_cast<long long>(bracket.ParentOrderId),
            bracket.Side,
            bracket.Qty,
            bracket.FilledQty,
            bracket.RemainingExitQty,
            bracket.EntryLimitPrice,
            bracket.TargetPoints,
            bracket.StopPoints,
            static_cast<long long>(bracket.TargetOrderId),
            static_cast<long long>(bracket.StopOrderId),
            bracket.Complete,
            note != nullptr ? note : "",
            sc.GlobalTradeSimulationIsOn ? 1 : 0,
            sc.SendOrdersToTradeService);
        AppendBridgeDiskLog(line.GetChars());
    }

    static TrackedBracket* FindBracketByParent(RuntimeState* state,
        const int64_t parentOrderId)
    {
        if (state == nullptr || parentOrderId <= 0)
            return nullptr;
        for (TrackedBracket& bracket : state->Brackets)
        {
            if (!bracket.Complete
                && bracket.ParentOrderId == parentOrderId)
            {
                return &bracket;
            }
        }
        return nullptr;
    }

    static TrackedBracket* FindBracketByChild(RuntimeState* state,
        const int64_t childOrderId, bool& targetFill)
    {
        targetFill = false;
        if (state == nullptr || childOrderId <= 0)
            return nullptr;
        for (TrackedBracket& bracket : state->Brackets)
        {
            if (bracket.Complete)
                continue;
            if (bracket.TargetOrderId == childOrderId)
            {
                targetFill = true;
                return &bracket;
            }
            if (bracket.StopOrderId == childOrderId)
                return &bracket;
        }
        return nullptr;
    }

    static void TrackBridgeParentBracket(SCStudyInterfaceRef sc,
        RuntimeState* state, const CommandSlot& cmd, const bool isBuy,
        const s_SCNewOrder& order)
    {
        if (state == nullptr || order.InternalOrderID == 0)
            return;
        const bool stopOnly =
            (cmd.Flags & CMD_FLAG_STOP_ONLY) != 0;
        const int effectiveTargetTicks = stopOnly ? 0 : cmd.TargetTicks;
        if (effectiveTargetTicks <= 0 && cmd.StopTicks <= 0)
            return;

        if (FindBracketByParent(state, order.InternalOrderID) != nullptr)
            return;

        TrackedBracket bracket;
        bracket.ParentOrderId =
            static_cast<int64_t>(order.InternalOrderID);
        bracket.Side = isBuy ? 1 : -1;
        bracket.Qty = cmd.Qty;
        bracket.EntryLimitPrice = order.Price1;
        bracket.TargetPoints =
            effectiveTargetTicks > 0 ? effectiveTargetTicks : 0;
        bracket.StopPoints = cmd.StopTicks > 0 ? cmd.StopTicks : 0;
        state->Brackets.push_back(bracket);

        if (state->Brackets.size() > 128)
            state->Brackets.erase(state->Brackets.begin(),
                state->Brackets.begin() + (state->Brackets.size() - 128));

        LogBracketEvent(sc, "track_parent", state->Brackets.back(),
            "waiting_for_fill");
    }

    static int64_t SubmitBracketChild(SCStudyInterfaceRef sc,
        TrackedBracket& bracket, const s_SCOrderFillData& fill,
        const bool submitTarget)
    {
        const int points = submitTarget
            ? bracket.TargetPoints : bracket.StopPoints;
        if (points <= 0 || fill.FillPrice <= 0.0)
            return 0;

        const bool parentBuy = bracket.Side > 0;
        const double offset = static_cast<double>(points);
        const double rawPrice = submitTarget
            ? (parentBuy ? fill.FillPrice + offset
                         : fill.FillPrice - offset)
            : (parentBuy ? fill.FillPrice - offset
                         : fill.FillPrice + offset);
        const double price = RoundToTickSize(rawPrice, sc.TickSize);
        const int qty = bracket.FilledQty > 0
            ? bracket.FilledQty : RoundedQuantity(fill.Quantity);
        if (price <= 0.0 || qty <= 0)
            return 0;

        s_SCNewOrder order;
        order.Reset();
        order.OrderQuantity = qty;
        order.OrderType = submitTarget
            ? SCT_ORDERTYPE_LIMIT : SCT_ORDERTYPE_STOP;
        order.Price1 = price;
        order.TimeInForce = SCT_TIF_DAY;
        SetBridgeOrderSymbolAndAccount(sc, order);
        order.TextTag.Format("%s %s parent=%lld",
            BRACKET_TAG_PREFIX,
            submitTarget ? "TARGET" : "STOP",
            static_cast<long long>(bracket.ParentOrderId));

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const double rc = parentBuy
            ? sc.BuyExit(order)
            : sc.SellExit(order);

        if (rc > 0.0 && order.InternalOrderID > 0)
        {
            if (submitTarget)
                bracket.TargetOrderId =
                    static_cast<int64_t>(order.InternalOrderID);
            else
                bracket.StopOrderId =
                    static_cast<int64_t>(order.InternalOrderID);
            LogBracketEvent(sc, submitTarget ? "target_submit"
                                             : "stop_submit",
                bracket, "accepted");
            return static_cast<int64_t>(order.InternalOrderID);
        }

        LogBracketEvent(sc, submitTarget ? "target_submit_failed"
                                         : "stop_submit_failed",
            bracket, "rejected");
        return 0;
    }

    static int64_t SubmitBracketChildFromEntryPrice(SCStudyInterfaceRef sc,
        TrackedBracket& bracket, const double entryPrice,
        const bool submitTarget)
    {
        const int points = submitTarget
            ? bracket.TargetPoints : bracket.StopPoints;
        if (points <= 0 || entryPrice <= 0.0)
            return 0;

        const bool parentBuy = bracket.Side > 0;
        const double offset = static_cast<double>(points);
        const double rawPrice = submitTarget
            ? (parentBuy ? entryPrice + offset : entryPrice - offset)
            : (parentBuy ? entryPrice - offset : entryPrice + offset);
        const double price = RoundToTickSize(rawPrice, sc.TickSize);
        const int qty = bracket.FilledQty > 0
            ? bracket.FilledQty : bracket.Qty;
        if (price <= 0.0 || qty <= 0)
            return 0;

        s_SCNewOrder order;
        order.Reset();
        order.OrderQuantity = qty;
        order.OrderType = submitTarget
            ? SCT_ORDERTYPE_LIMIT : SCT_ORDERTYPE_STOP;
        order.Price1 = price;
        order.TimeInForce = SCT_TIF_DAY;
        SetBridgeOrderSymbolAndAccount(sc, order);
        order.TextTag.Format("%s %s position_recovery parent=%lld",
            BRACKET_TAG_PREFIX,
            submitTarget ? "TARGET" : "STOP",
            static_cast<long long>(bracket.ParentOrderId));

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const double rc = parentBuy
            ? sc.BuyExit(order)
            : sc.SellExit(order);

        if (rc > 0.0 && order.InternalOrderID > 0)
        {
            if (submitTarget)
                bracket.TargetOrderId =
                    static_cast<int64_t>(order.InternalOrderID);
            else
                bracket.StopOrderId =
                    static_cast<int64_t>(order.InternalOrderID);
            LogBracketEvent(sc, submitTarget
                    ? "target_submit_position_recovery"
                    : "stop_submit_position_recovery",
                bracket, "accepted");
            return static_cast<int64_t>(order.InternalOrderID);
        }

        LogBracketEvent(sc, submitTarget
                ? "target_submit_position_recovery_failed"
                : "stop_submit_position_recovery_failed",
            bracket, "rejected");
        return 0;
    }

    static void CancelBracketSibling(SCStudyInterfaceRef sc,
        TrackedBracket& bracket, const bool targetFilled)
    {
        const int64_t siblingOrderId = targetFilled
            ? bracket.StopOrderId : bracket.TargetOrderId;
        if (siblingOrderId <= 0)
        {
            bracket.Complete = 1;
            return;
        }

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const int rc = sc.CancelOrder(
            static_cast<uint32_t>(siblingOrderId));
        bracket.Complete = 1;
        LogBracketEvent(sc,
            targetFilled ? "target_fill_cancel_stop"
                         : "stop_fill_cancel_target",
            bracket, rc > 0 ? "cancel_sent" : "cancel_failed");
    }

    static void CancelSierraAttachedChildrenForDomParent(
        SCStudyInterfaceRef sc, const CommandSlot& cmd,
        const int parentOrderId)
    {
        if (parentOrderId <= 0)
            return;

        int targetOrderId = 0;
        int stopOrderId = 0;
        sc.GetAttachedOrderIDsForParentOrder(parentOrderId,
            targetOrderId, stopOrderId);

        if (targetOrderId <= 0 && stopOrderId <= 0)
            return;

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        if (targetOrderId > 0)
        {
            const int rc = sc.CancelOrder(
                static_cast<uint32_t>(targetOrderId));
            LogBridgeOrderResult(sc, cmd, "CANCEL_GUI_TARGET", 0, 0.0,
                static_cast<double>(rc), targetOrderId,
                rc > 0 ? "CANCEL_SENT" : "CANCEL_FAILED");
        }
        if (stopOrderId > 0)
        {
            const int rc = sc.CancelOrder(
                static_cast<uint32_t>(stopOrderId));
            LogBridgeOrderResult(sc, cmd, "CANCEL_GUI_STOP", 0, 0.0,
                static_cast<double>(rc), stopOrderId,
                rc > 0 ? "CANCEL_SENT" : "CANCEL_FAILED");
        }
    }

    static int CurrentPositionQuantity(SCStudyInterfaceRef sc)
    {
        const SCString& tradeSymbol = sc.GetTradeSymbol();
        s_SCPositionData position;
        if (sc.GetTradePositionForSymbolAndAccount(position, tradeSymbol,
                sc.SelectedTradeAccount) <= 0)
        {
            return 0;
        }
        const double qty = position.PositionQuantity;
        const int rounded = static_cast<int>(std::floor(
            std::fabs(qty) + 0.5));
        return qty < 0.0 ? -rounded : rounded;
    }

    static bool GetCurrentPositionSnapshot(SCStudyInterfaceRef sc,
        int& qty, double& averagePrice)
    {
        qty = 0;
        averagePrice = 0.0;

        const SCString& tradeSymbol = sc.GetTradeSymbol();
        s_SCPositionData position;
        if (sc.GetTradePositionForSymbolAndAccount(position, tradeSymbol,
                sc.SelectedTradeAccount) <= 0)
        {
            return false;
        }

        const double rawQty = position.PositionQuantity;
        const int rounded = static_cast<int>(std::floor(
            std::fabs(rawQty) + 0.5));
        qty = rawQty < 0.0 ? -rounded : rounded;
        averagePrice = static_cast<double>(position.AveragePrice);
        return qty != 0 && averagePrice > 0.0;
    }

    static bool ParentOrderStillWorking(SCStudyInterfaceRef sc,
        const int64_t parentOrderId)
    {
        if (parentOrderId <= 0)
            return false;

        s_SCTradeOrder parent;
        const int found = sc.GetOrderByOrderID(
            static_cast<uint64_t>(parentOrderId), parent);
        return found > 0 && parent.IsWorking();
    }

    static void ReduceBracketChildToQty(SCStudyInterfaceRef sc,
        TrackedBracket& bracket, int64_t& childOrderId,
        const int desiredQty, const bool targetChild)
    {
        if (childOrderId <= 0)
            return;

        s_SCTradeOrder order;
        const int found = sc.GetOrderByOrderID(
            static_cast<uint64_t>(childOrderId), order);
        if (found <= 0 || !order.IsWorking())
        {
            if (desiredQty <= 0)
                childOrderId = 0;
            return;
        }

        const int observedQty = RoundedQuantity(order.OrderQuantity);
        if (desiredQty <= 0)
        {
            sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
            const int rc = sc.CancelOrder(order.InternalOrderID);
            if (rc > 0)
                childOrderId = 0;
            LogBracketEvent(sc,
                targetChild ? "target_cancel_reduce"
                            : "stop_cancel_reduce",
                bracket, rc > 0 ? "cancel_sent" : "cancel_failed");
            return;
        }

        if (observedQty <= desiredQty)
            return;

        s_SCNewOrder modify;
        modify.Reset();
        modify.InternalOrderID = order.InternalOrderID;
        modify.OrderQuantity = desiredQty;

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const int rc = sc.ModifyOrder(modify);
        LogBracketEvent(sc,
            targetChild ? "target_qty_reduce" : "stop_qty_reduce",
            bracket, rc > 0 ? "modify_sent" : "modify_failed");
    }

    static void ReconcileBracketExitQuantities(SCStudyInterfaceRef sc,
        RuntimeState* state)
    {
        if (state == nullptr)
            return;

        const int positionQty = CurrentPositionQuantity(sc);
        const int currentSide = positionQty > 0 ? 1
            : (positionQty < 0 ? -1 : 0);
        int remainingPosition = std::abs(positionQty);

        for (TrackedBracket& bracket : state->Brackets)
        {
            if (bracket.Complete || bracket.FilledQty <= 0)
                continue;

            int desiredQty = 0;
            if (currentSide != 0 && bracket.Side == currentSide
                && remainingPosition > 0)
            {
                desiredQty = bracket.FilledQty < remainingPosition
                    ? bracket.FilledQty : remainingPosition;
                remainingPosition -= desiredQty;
            }

            bracket.RemainingExitQty = desiredQty;
            ReduceBracketChildToQty(sc, bracket, bracket.TargetOrderId,
                desiredQty, true);
            ReduceBracketChildToQty(sc, bracket, bracket.StopOrderId,
                desiredQty, false);

            if (desiredQty <= 0)
            {
                bracket.Complete = 1;
                LogBracketEvent(sc, "position_reduced_out", bracket,
                    "children_cancelled_or_inactive");
            }
        }
    }

    static void ReconcileFlatBrackets(SCStudyInterfaceRef sc,
        RuntimeState* state)
    {
        if (state == nullptr || CurrentPositionQuantity(sc) != 0)
            return;

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        for (TrackedBracket& bracket : state->Brackets)
        {
            if (bracket.Complete || bracket.FilledQty <= 0)
                continue;

            int cancelCount = 0;
            if (bracket.TargetOrderId > 0)
            {
                const int rc = sc.CancelOrder(
                    static_cast<uint32_t>(bracket.TargetOrderId));
                if (rc > 0)
                    ++cancelCount;
            }
            if (bracket.StopOrderId > 0)
            {
                const int rc = sc.CancelOrder(
                    static_cast<uint32_t>(bracket.StopOrderId));
                if (rc > 0)
                    ++cancelCount;
            }
            bracket.Complete = 1;
            LogBracketEvent(sc, "flat_reconcile", bracket,
                cancelCount > 0 ? "cancel_sent" : "no_working_children");
        }
    }

    static void ProcessManualBrackets(SCStudyInterfaceRef sc,
        RuntimeState* state, const bool enabled)
    {
        if (state == nullptr)
            return;

        const int fillCount = sc.GetOrderFillArraySize();
        if (!enabled || !sc.GlobalTradeSimulationIsOn)
        {
            state->BracketFillCursorInitialized = 0;
            state->LastBracketFillCount = fillCount;
            return;
        }

        for (TrackedBracket& bracket : state->Brackets)
        {
            if (bracket.Complete
                || bracket.FilledQty > 0
                || bracket.TargetOrderId > 0
                || bracket.StopOrderId > 0)
            {
                continue;
            }

            for (int fillIndex = fillCount - 1; fillIndex >= 0; --fillIndex)
            {
                s_SCOrderFillData fill;
                fill.Clear();
                if (sc.GetOrderFillEntry(static_cast<unsigned int>(fillIndex),
                        fill) == 0)
                {
                    continue;
                }
                if (!FillMatchesCurrentChart(fill, sc)
                    || fill.InternalOrderID != bracket.ParentOrderId)
                {
                    continue;
                }

                bracket.FilledQty = RoundedQuantity(fill.Quantity);
                if (bracket.FilledQty <= 0)
                    bracket.FilledQty = bracket.Qty;
                bracket.RemainingExitQty = bracket.FilledQty;
                LogBracketEvent(sc, "parent_fill_recovered", bracket,
                    "submitting_children");
                SubmitBracketChild(sc, bracket, fill, true);
                SubmitBracketChild(sc, bracket, fill, false);
                break;
            }
        }

        int positionQty = 0;
        double positionAveragePrice = 0.0;
        const bool hasPosition = GetCurrentPositionSnapshot(sc,
            positionQty, positionAveragePrice);
        if (hasPosition)
        {
            for (TrackedBracket& bracket : state->Brackets)
            {
                if (bracket.Complete
                    || bracket.FilledQty > 0
                    || bracket.TargetOrderId > 0
                    || bracket.StopOrderId > 0)
                {
                    continue;
                }
                if ((positionQty > 0 && bracket.Side <= 0)
                    || (positionQty < 0 && bracket.Side >= 0))
                {
                    continue;
                }
                if (ParentOrderStillWorking(sc, bracket.ParentOrderId))
                    continue;

                const int absPositionQty = std::abs(positionQty);
                if (bracket.Qty > absPositionQty)
                    continue;

                bracket.FilledQty = bracket.Qty;
                bracket.RemainingExitQty = bracket.FilledQty;
                LogBracketEvent(sc, "parent_fill_position_recovery", bracket,
                    "submitting_children");
                SubmitBracketChildFromEntryPrice(sc, bracket,
                    positionAveragePrice, true);
                SubmitBracketChildFromEntryPrice(sc, bracket,
                    positionAveragePrice, false);
            }
        }

        ReconcileBracketExitQuantities(sc, state);

        if (!state->BracketFillCursorInitialized)
        {
            state->LastBracketFillCount = 0;
            state->BracketFillCursorInitialized = 1;
        }
        if (fillCount < state->LastBracketFillCount)
        {
            state->LastBracketFillCount = fillCount;
            return;
        }
        if (fillCount <= state->LastBracketFillCount)
            return;

        for (int fillIndex = state->LastBracketFillCount;
            fillIndex < fillCount; ++fillIndex)
        {
            s_SCOrderFillData fill;
            fill.Clear();
            if (sc.GetOrderFillEntry(static_cast<unsigned int>(fillIndex),
                    fill) == 0)
            {
                continue;
            }
            if (!FillMatchesCurrentChart(fill, sc))
                continue;

            bool targetFill = false;
            TrackedBracket* childBracket = FindBracketByChild(state,
                fill.InternalOrderID, targetFill);
            if (childBracket != nullptr)
            {
                LogBracketEvent(sc,
                    targetFill ? "target_fill" : "stop_fill",
                    *childBracket, "reconcile_exit_quantities");
                ReconcileBracketExitQuantities(sc, state);
                continue;
            }

            TrackedBracket* bracket = FindBracketByParent(state,
                fill.InternalOrderID);
            if (bracket == nullptr)
                continue;
            if (bracket->TargetOrderId > 0 || bracket->StopOrderId > 0)
                continue;

            bracket->FilledQty = RoundedQuantity(fill.Quantity);
            if (bracket->FilledQty <= 0)
                bracket->FilledQty = bracket->Qty;
            bracket->RemainingExitQty = bracket->FilledQty;
            LogBracketEvent(sc, "parent_fill", *bracket,
                "submitting_children");
            SubmitBracketChild(sc, *bracket, fill, true);
            SubmitBracketChild(sc, *bracket, fill, false);
            ReconcileBracketExitQuantities(sc, state);
        }

        state->LastBracketFillCount = fillCount;
    }

    static bool IsStopParentEntry(SCStudyInterfaceRef sc, const bool isBuy,
        const double price)
    {
        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        if (isBuy)
        {
            const double bid = static_cast<double>(sc.Bid);
            return bid > 0.0 && price > bid + tickSize * 0.25;
        }

        const double ask = static_cast<double>(sc.Ask);
        return ask > 0.0 && price < ask - tickSize * 0.25;
    }

    static void SubmitSimLimitProbe(SCStudyInterfaceRef sc,
        StatusRing* statusRing, RuntimeState* state,
        const CommandSlot& cmd, const bool isBuy)
    {
        if (cmd.Qty <= 0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 2, 0, 0.0,
                "REJECT_QTY_MUST_BE_POSITIVE");
            return;
        }
        if (cmd.Price <= 0.0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 3, 0, 0.0,
                "REJECT_PRICE_MUST_BE_POSITIVE");
            return;
        }
        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);

        s_SCNewOrder order;
        order.Reset();
        order.OrderQuantity = cmd.Qty;
        order.Price1 = RoundToTickSize(cmd.Price, sc.TickSize);
        const bool isStopParent = IsStopParentEntry(sc, isBuy, order.Price1);
        order.OrderType = isStopParent
            ? SCT_ORDERTYPE_STOP : SCT_ORDERTYPE_LIMIT;
        order.TimeInForce = SCT_TIF_DAY;
        SetBridgeOrderSymbolAndAccount(sc, order);
        const bool directAttached =
            ConfigureDirectAttachedOrders(sc, cmd, order);
        order.TextTag = isStopParent
            ? "DOMSTATS STOP ENTRY" : "DOMSTATS LIMIT ENTRY";

        const double rc = isBuy ? sc.BuyEntry(order) : sc.SellEntry(order);
        if (rc > 0.0 && order.InternalOrderID > 0)
        {
            LogBridgeOrderResult(sc, cmd,
                isBuy
                    ? (isStopParent ? "BUY_STOP" : "BUY_LIMIT")
                    : (isStopParent ? "SELL_STOP" : "SELL_LIMIT"),
                cmd.Qty, order.Price1, rc,
                static_cast<int64_t>(order.InternalOrderID), "ACCEPTED");
            PublishStatus(statusRing, cmd, STATUS_ACCEPTED, 0,
                static_cast<int64_t>(order.InternalOrderID), order.Price1,
                isBuy
                    ? (isStopParent ? "BRIDGE_BUY_STOP_ACCEPTED"
                                    : "BRIDGE_BUY_LIMIT_ACCEPTED")
                    : (isStopParent ? "BRIDGE_SELL_STOP_ACCEPTED"
                                    : "BRIDGE_SELL_LIMIT_ACCEPTED"));
            if (!directAttached)
            {
                CancelSierraAttachedChildrenForDomParent(sc, cmd,
                    static_cast<int>(order.InternalOrderID));
                TrackBridgeParentBracket(sc, state, cmd, isBuy, order);
            }
            else
            {
                LogBridgeOrderResult(sc, cmd, "DIRECT_ATTACHED",
                    cmd.Qty, order.Price1, rc,
                    static_cast<int64_t>(order.InternalOrderID),
                    "SIERRA_ATTACHED_STOP_TARGET");
            }
            return;
        }

        LogBridgeOrderResult(sc, cmd,
            isBuy
                ? (isStopParent ? "BUY_STOP" : "BUY_LIMIT")
                : (isStopParent ? "SELL_STOP" : "SELL_LIMIT"),
            cmd.Qty, order.Price1, rc,
            static_cast<int64_t>(order.InternalOrderID), "FAILED");
        PublishStatus(statusRing, cmd, STATUS_REJECTED, 4,
            static_cast<int64_t>(order.InternalOrderID), order.Price1,
            isBuy
                ? (isStopParent ? "BRIDGE_BUY_STOP_FAILED"
                                : "BRIDGE_BUY_LIMIT_FAILED")
                : (isStopParent ? "BRIDGE_SELL_STOP_FAILED"
                                : "BRIDGE_SELL_LIMIT_FAILED"));
    }

    static bool IsVisibleWorkingOrder(s_SCTradeOrder& order)
    {
        if (!order.IsWorking())
            return false;
        if (order.InternalOrderID == 0)
            return false;
        if (order.Price1 <= 0.0)
            return false;
        if (order.BuySell != BSE_BUY && order.BuySell != BSE_SELL)
            return false;
        return true;
    }

    static bool IsBridgeParentLimitOrder(SCStudyInterfaceRef sc,
        s_SCTradeOrder& order)
    {
        if (!IsVisibleWorkingOrder(order))
            return false;
        if (!order.IsLimitOrder())
            return false;
        if (IsDomBracketOrder(order))
            return false;
        if (order.ParentInternalOrderID != 0)
            return false;
        if (order.SourceChartNumber != 0
            && order.SourceChartNumber != sc.ChartNumber)
        {
            return false;
        }
        return true;
    }

    static bool GetBridgeParentLimitOrderById(SCStudyInterfaceRef sc,
        const int64_t orderId, s_SCTradeOrder& order)
    {
        if (orderId <= 0)
            return false;

        const int found = sc.GetOrderByOrderID(
            static_cast<uint64_t>(orderId), order);
        if (found <= 0)
            return false;

        return IsBridgeParentLimitOrder(sc, order);
    }

    static bool GetVisibleWorkingOrderById(SCStudyInterfaceRef sc,
        const int64_t orderId, s_SCTradeOrder& order)
    {
        if (orderId <= 0)
            return false;

        const int found = sc.GetOrderByOrderID(
            static_cast<uint64_t>(orderId), order);
        if (found <= 0)
            return false;

        return IsVisibleWorkingOrder(order);
    }

    static const char* WorkingOrderSnapshotRejectReason(
        s_SCTradeOrder& order)
    {
        if (!order.IsWorking())
            return "not_working";
        if (order.InternalOrderID == 0)
            return "no_internal_id";
        if (order.Price1 <= 0.0)
            return "no_price";
        if (order.BuySell != BSE_BUY && order.BuySell != BSE_SELL)
            return "bad_side";
        if (order.ParentInternalOrderID != 0)
            return "accepted_attached";
        if (!order.IsLimitOrder())
            return "accepted_nonlimit";
        return "accepted_parent_limit";
    }

    static int32_t ResolveWorkingOrderDisplayQty(SCStudyInterfaceRef sc,
        s_SCTradeOrder& order)
    {
        int32_t qty = static_cast<int32_t>(std::floor(
            order.OrderQuantity + 0.5));
        if (qty > 0)
            return qty;

        if (order.ParentInternalOrderID != 0)
        {
            s_SCTradeOrder parent;
            if (sc.GetOrderByOrderID(order.ParentInternalOrderID, parent) > 0)
            {
                qty = static_cast<int32_t>(std::floor(
                    parent.OrderQuantity + 0.5));
                if (qty > 0)
                    return qty;
            }
        }

        const SCString& tradeSymbol = sc.GetTradeSymbol();
        s_SCPositionData position;
        if (sc.GetTradePositionForSymbolAndAccount(position, tradeSymbol,
                sc.SelectedTradeAccount) > 0)
        {
            qty = static_cast<int32_t>(std::floor(
                std::fabs(position.PositionQuantity) + 0.5));
            if (qty > 0)
                return qty;
        }

        return 1;
    }

    static void PublishWorkingOrdersSnapshot(SCStudyInterfaceRef sc)
    {
        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);

        WorkingOrdersSnapshot* shared = EnsureWorkingOrdersMapping(sc);
        if (shared == nullptr)
            return;

        uint32_t seq = shared->Header.Sequence + 1;
        if ((seq & 1U) == 0)
            ++seq;
        shared->Header.Sequence = seq;
        MemoryBarrier();

        shared->Header.LayoutVersion = WORKING_ORDERS_LAYOUT_VERSION;
        shared->Header.Enabled = 1;
        shared->Header.ChartNumber = static_cast<uint32_t>(sc.ChartNumber);
        ++shared->Header.UpdateCounter;
        shared->Header.LastUpdateUnixMs = CurrentUnixMilliseconds();

        const SCString& tradeSymbol = sc.GetTradeSymbol();
        const char* symbol = tradeSymbol.GetChars();
        const char* account = sc.SelectedTradeAccount.GetChars();

        int count = 0;
        int orderIndex = 0;
        s_SCTradeOrder order;
        while (count < MAX_WORKING_ORDERS
            && sc.GetOrderForSymbolAndAccountByIndex(
                symbol, account, orderIndex, order)
                    != SCTRADING_ORDER_ERROR)
        {
            ++orderIndex;
            if (!IsVisibleWorkingOrder(order))
                continue;

            int side = 0;
            if (order.BuySell == BSE_BUY)
                side = 1;
            else if (order.BuySell == BSE_SELL)
                side = -1;
            else
                continue;

            WorkingOrderSlot& slot = shared->Orders[count];
            std::memset(&slot, 0, sizeof(slot));
            slot.OrderId = static_cast<int64_t>(order.InternalOrderID);
            slot.Side = side;
            slot.Qty = ResolveWorkingOrderDisplayQty(sc, order);
            slot.Price = order.Price1;
            slot.BuySellRaw = static_cast<int32_t>(order.BuySell);
            slot.Flags = (order.ParentInternalOrderID != 0
                    ? WORK_FLAG_ATTACHED : 0)
                | (order.IsLimitOrder() ? WORK_FLAG_LIMIT : 0)
                | (IsDomBracketOrder(order) ? WORK_FLAG_DOM_BRACKET : 0);
            ++count;
        }

        for (int i = count; i < MAX_WORKING_ORDERS; ++i)
            std::memset(&shared->Orders[i], 0, sizeof(shared->Orders[i]));

        shared->Header.Count = static_cast<uint32_t>(count);
        MemoryBarrier();
        shared->Header.Sequence = seq + 1;

        static int64_t lastDebugLogMs = 0;
        const int64_t nowMs = CurrentUnixMilliseconds();
        if (WORKING_ORDER_SNAPSHOT_DEBUG && count == 0
            && nowMs - lastDebugLogMs >= 1000)
        {
            lastDebugLogMs = nowMs;
            int seen = 0;
            int debugIndex = 0;
            s_SCTradeOrder debugOrder;
            SCString summary;
            summary.Format("DOMSTATS %s WORK SNAPSHOT DEBUG begin "
                "chart=%d chartSymbol=%s actionSymbol=%s account=%s "
                "scanSymbol=%s globalSim=%d sendToService=%d",
                BUILD,
                sc.ChartNumber,
                sc.Symbol.GetChars(),
                sc.TradeAndCurrentQuoteSymbol.GetChars(),
                sc.SelectedTradeAccount.GetChars(),
                symbol,
                sc.GlobalTradeSimulationIsOn,
                sc.SendOrdersToTradeService);
            AppendBridgeDiskLog(summary.GetChars());

            while (seen < 16
                && sc.GetOrderForSymbolAndAccountByIndex(
                    symbol, account, debugIndex, debugOrder)
                        != SCTRADING_ORDER_ERROR)
            {
                ++debugIndex;
                ++seen;
                SCString msg;
                msg.Format("DOMSTATS %s WORK ORDER idx=%d id=%u "
                    "working=%d status=%d limit=%d parent=%u price=%.4f "
                    "qty=%.2f buySell=%d sourceChart=%d type=%d symbol=%s "
                    "reason=%s",
                    BUILD,
                    debugIndex - 1,
                    (unsigned)debugOrder.InternalOrderID,
                    debugOrder.IsWorking() ? 1 : 0,
                    (int)debugOrder.OrderStatusCode,
                    debugOrder.IsLimitOrder() ? 1 : 0,
                    (unsigned)debugOrder.ParentInternalOrderID,
                    debugOrder.Price1,
                    debugOrder.OrderQuantity,
                    (int)debugOrder.BuySell,
                    debugOrder.SourceChartNumber,
                    debugOrder.OrderTypeAsInt,
                    debugOrder.Symbol.GetChars(),
                    WorkingOrderSnapshotRejectReason(debugOrder));
                AppendBridgeDiskLog(msg.GetChars());
            }

            if (seen == 0)
            {
                SCString none;
                none.Format("DOMSTATS %s WORK SNAPSHOT DEBUG no_orders_seen "
                    "symbol=%s account=%s",
                    BUILD,
                    symbol,
                    account);
                AppendBridgeDiskLog(none.GetChars());
            }
        }
    }

    static void FlattenAndCancelSim(SCStudyInterfaceRef sc,
        StatusRing* statusRing, const CommandSlot& cmd)
    {
        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const int rc = sc.FlattenAndCancelAllOrders();
        LogBridgeOrderResult(sc, cmd, "FLATTEN_CANCEL", 0, 0.0,
            static_cast<double>(rc), 0,
            rc >= 0 ? "SENT" : "FAILED");
        PublishStatus(statusRing, cmd,
            rc >= 0 ? STATUS_ACCEPTED : STATUS_REJECTED,
            rc, 0, 0.0,
            rc >= 0 ? "SIM_FLATTEN_CANCEL_SENT"
                    : "SIM_FLATTEN_CANCEL_FAILED");
    }

    static void CancelAllBridgeOrders(SCStudyInterfaceRef sc,
        StatusRing* statusRing, const CommandSlot& cmd)
    {
        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        const int rc = sc.CancelAllOrders();
        LogBridgeOrderResult(sc, cmd, "CANCEL_ALL", 0, 0.0,
            static_cast<double>(rc), 0,
            rc >= 0 ? "SENT" : "FAILED");
        PublishStatus(statusRing, cmd,
            rc >= 0 ? STATUS_ACCEPTED : STATUS_REJECTED,
            rc, 0, 0.0,
            rc >= 0 ? "CANCEL_ALL_SENT"
                    : "CANCEL_ALL_FAILED");
    }

    static void MoveAllSimLimitOrders(SCStudyInterfaceRef sc,
        StatusRing* statusRing, const CommandSlot& cmd, const int direction)
    {
        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        const int requestedTicks = cmd.TargetTicks != 0
            ? std::abs(cmd.TargetTicks) : 1;
        const double delta = direction * requestedTicks * tickSize;

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);

        int attempted = 0;
        int changed = 0;
        int lastRc = 0;
        double lastPrice = 0.0;

        const SCString& tradeSymbol = sc.GetTradeSymbol();
        const char* symbol = tradeSymbol.GetChars();
        const char* account = sc.SelectedTradeAccount.GetChars();

        int orderIndex = 0;
        s_SCTradeOrder order;
        while (sc.GetOrderForSymbolAndAccountByIndex(
            symbol, account, orderIndex, order) != SCTRADING_ORDER_ERROR)
        {
            ++orderIndex;
            if (!IsBridgeParentLimitOrder(sc, order))
                continue;

            s_SCNewOrder modify;
            modify.Reset();
            modify.InternalOrderID = order.InternalOrderID;
            modify.Price1 = RoundToTickSize(order.Price1 + delta, tickSize);

            ++attempted;
            lastRc = sc.ModifyOrder(modify);
            lastPrice = modify.Price1;
            LogBridgeOrderResult(sc, cmd,
                direction < 0 ? "MOVE_LIMIT_DOWN" : "MOVE_LIMIT_UP",
                0, modify.Price1, static_cast<double>(lastRc),
                static_cast<int64_t>(order.InternalOrderID),
                lastRc > 0 ? "SENT" : "FAILED");
            if (lastRc > 0)
                ++changed;
        }

        if (attempted == 0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 5, 0, 0.0,
                direction < 0 ? "SIM_MOVE_DOWN_NO_LIMITS"
                              : "SIM_MOVE_UP_NO_LIMITS");
            return;
        }

        PublishStatus(statusRing, cmd,
            changed > 0 ? STATUS_ACCEPTED : STATUS_REJECTED,
            lastRc, changed, lastPrice,
            direction < 0 ? "SIM_MOVE_DOWN_SENT" : "SIM_MOVE_UP_SENT");
    }

    static void MoveSingleBridgeOrder(SCStudyInterfaceRef sc,
        StatusRing* statusRing, const CommandSlot& cmd)
    {
        if (cmd.TargetOrderId <= 0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 6, 0, 0.0,
                "BRIDGE_MOVE_ORDER_REJECT_NO_ID");
            return;
        }
        if (cmd.NewPrice <= 0.0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 7,
                cmd.TargetOrderId, 0.0,
                "BRIDGE_MOVE_ORDER_REJECT_NO_PRICE");
            return;
        }

        s_SCTradeOrder existing;
        if (!GetVisibleWorkingOrderById(sc, cmd.TargetOrderId, existing))
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 10,
                cmd.TargetOrderId, 0.0,
                "BRIDGE_MOVE_ORDER_REJECT_NOT_VISIBLE_ORDER");
            return;
        }

        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);

        s_SCNewOrder modify;
        modify.Reset();
        modify.InternalOrderID = existing.InternalOrderID;
        modify.Price1 = RoundToTickSize(cmd.NewPrice, tickSize);

        const int rc = sc.ModifyOrder(modify);
        LogBridgeOrderResult(sc, cmd, "MOVE_ORDER", 0, modify.Price1,
            static_cast<double>(rc), cmd.TargetOrderId,
            rc > 0 ? "SENT" : "FAILED");
        PublishStatus(statusRing, cmd,
            rc > 0 ? STATUS_ACCEPTED : STATUS_REJECTED,
            rc, cmd.TargetOrderId, modify.Price1,
            rc > 0 ? "BRIDGE_MOVE_ORDER_SENT"
                   : "BRIDGE_MOVE_ORDER_FAILED");
    }

    static void CancelSingleBridgeOrder(SCStudyInterfaceRef sc,
        StatusRing* statusRing, const CommandSlot& cmd)
    {
        if (cmd.TargetOrderId <= 0)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 8, 0, 0.0,
                "BRIDGE_CANCEL_ORDER_REJECT_NO_ID");
            return;
        }

        sc.SendOrdersToTradeService = ResolveBridgeSendToTradeService(sc);
        s_SCTradeOrder existing;
        if (!GetBridgeParentLimitOrderById(sc, cmd.TargetOrderId, existing))
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 11,
                cmd.TargetOrderId, 0.0,
                "BRIDGE_CANCEL_ORDER_REJECT_NOT_BRIDGE_ORDER");
            return;
        }

        const int rc = sc.CancelOrder(existing.InternalOrderID);
        LogBridgeOrderResult(sc, cmd, "CANCEL_ORDER", 0, 0.0,
            static_cast<double>(rc), cmd.TargetOrderId,
            rc > 0 ? "SENT" : "FAILED");
        PublishStatus(statusRing, cmd,
            rc > 0 ? STATUS_ACCEPTED : STATUS_REJECTED,
            rc, cmd.TargetOrderId, 0.0,
            rc > 0 ? "BRIDGE_CANCEL_ORDER_SENT"
                   : "BRIDGE_CANCEL_ORDER_FAILED");
    }

    static void ProcessCommandRing(SCStudyInterfaceRef sc,
        RuntimeState* state, const bool orderBridgeCommandsEnabled)
    {
        CommandRing* commandRing = EnsureCommandMapping(sc);
        StatusRing* statusRing = EnsureStatusMapping(sc);
        if (commandRing == nullptr || statusRing == nullptr)
            return;

        uint64_t tail = commandRing->Header.Tail;
        const uint64_t head = commandRing->Header.Head;
        while (tail != head)
        {
            CommandSlot& cmd = commandRing->Slots[tail & RING_SLOT_MASK];
            if (cmd.CommandId != 0)
            {
                if (ORDER_BRIDGE_VERBOSE_LOGGING)
                {
                    SCString received;
                    received.Format("DOMSTATS %s RECEIVE cmd=%llu action=%u "
                        "qty=%d price=%.4f targetTicks=%d stopTicks=%d "
                        "auto=%d chartAuto=%d",
                        BUILD,
                        static_cast<unsigned long long>(cmd.CommandId),
                        cmd.Action,
                        cmd.Qty,
                        cmd.Price,
                        cmd.TargetTicks,
                        cmd.StopTicks,
                        sc.IsAutoTradingEnabled,
                        sc.IsAutoTradingOptionEnabledForChart);
                    sc.AddMessageToLog(received, 0);
                    AppendBridgeDiskLog(received.GetChars());
                }

                if (cmd.Action == CMD_NOP)
                {
                    PublishStatus(statusRing, cmd, STATUS_ACCEPTED, 0, 0, 0.0,
                        "PING_OK");
                }
                else if (!orderBridgeCommandsEnabled)
                {
                    PublishStatus(statusRing, cmd, STATUS_REJECTED, 9, 0, 0.0,
                        "ORDER_BRIDGE_DISABLED_BY_INPUT");
                }
                else if (cmd.Action == CMD_CANCEL_ALL)
                {
                    CancelAllBridgeOrders(sc, statusRing, cmd);
                }
                else if (cmd.Action == CMD_FLATTEN)
                {
                    FlattenAndCancelSim(sc, statusRing, cmd);
                }
                else if (cmd.Action == CMD_CANCEL_ORDER)
                {
                    CancelSingleBridgeOrder(sc, statusRing, cmd);
                }
                else if (cmd.Action == CMD_BUY_LIMIT)
                {
                    SubmitSimLimitProbe(sc, statusRing, state, cmd, true);
                }
                else if (cmd.Action == CMD_SELL_LIMIT)
                {
                    SubmitSimLimitProbe(sc, statusRing, state, cmd, false);
                }
                else if (cmd.Action == CMD_MOVE_ORDER)
                {
                    MoveSingleBridgeOrder(sc, statusRing, cmd);
                }
                else if (cmd.Action == CMD_MOVE_LIMITS_DOWN)
                {
                    MoveAllSimLimitOrders(sc, statusRing, cmd, -1);
                }
                else if (cmd.Action == CMD_MOVE_LIMITS_UP)
                {
                    MoveAllSimLimitOrders(sc, statusRing, cmd, 1);
                }
                else
                {
                    PublishStatus(statusRing, cmd, STATUS_REJECTED, 1, 0, 0.0,
                        "ORDER_ACTIONS_DISABLED_IN_PROBE_BUILD");
                }
                cmd.Consumed = 1;
            }
            ++tail;
        }
        MemoryBarrier();
        commandRing->Header.Tail = tail;
    }

    static void PublishBridgeHeartbeat(SCStudyInterfaceRef sc)
    {
        BridgeSnapshot* bridge = EnsureBridgeMapping(sc);
        if (bridge == nullptr)
            return;

        bridge->LayoutVersion = BRIDGE_LAYOUT_VERSION;
        bridge->SierraEnabled = 1;
        bridge->SierraGlobalSimulation =
            sc.GlobalTradeSimulationIsOn ? 1U : 0U;
        ++bridge->SierraHeartbeat;
        bridge->SierraUnixMs = CurrentUnixMilliseconds();
        bridge->LastSierraReadAppHeartbeat = bridge->AppHeartbeat;
    }

    static void DrawVersionLabel(SCStudyInterfaceRef sc, const bool force)
    {
        if (sc.ArraySize <= 0)
            return;

        const int index = sc.ArraySize - 1;
        const int nowSecond =
            static_cast<int>(CurrentUnixMilliseconds() / 1000);
        int& lastIndex = sc.GetPersistentInt(PERSISTENT_VERSION_LABEL_INDEX);
        int& lastSecond =
            sc.GetPersistentInt(PERSISTENT_VERSION_LABEL_SECOND);
        if (!force && lastIndex == index && lastSecond == nowSecond)
            return;

        lastIndex = index;
        lastSecond = nowSecond;
        const double tickSize = sc.TickSize > 0.0f
            ? static_cast<double>(sc.TickSize) : 0.25;
        const float price =
            static_cast<float>(sc.High[index] + tickSize * 12.0);

        SCString label;
        label.Format("DOMSTATS %s", BUILD);

        s_UseTool text;
        text.Clear();
        text.ChartNumber = sc.ChartNumber;
        text.Region = 0;
        text.DrawingType = DRAWING_TEXT;
        text.LineNumber = LINE_VERSION_LABEL;
        text.AddMethod = UTAM_ADD_OR_ADJUST;
        text.BeginIndex = index;
        text.BeginValue = price;
        text.Text = label;
        text.Color = RGB(255, 255, 0);
        text.FontSize = 12;
        text.FontBold = 1;
        text.TransparentLabelBackground = 0;
        text.FontBackColor = RGB(0, 0, 0);
        text.AllowSaveToChartbook = 0;
        sc.UseTool(text);
    }
}

SCSFExport scsf_ChrisStudies_DOM_external_DOMStats(SCStudyInterfaceRef sc)
{
    if (sc.SetDefaults)
    {
        SCString name;
        name.Format("02_DOM_BOOK_ORDERS (%s)",
            ChrisDOMStats::BUILD);
        sc.GraphName = name;
        sc.StudyDescription =
            "LIVE-only DOM external feed for market depth, recent bid/ask "
            "tape, working orders, and DOM order commands. This is the study "
            "that receives and submits orders from CHRIS DOM.";
        sc.AutoLoop = 0;
        sc.GraphRegion = 0;
        sc.UpdateAlways = 1;
        sc.ChartUpdateIntervalInMilliseconds = 10;
        sc.UsesMarketDepthData = 1;
        for (int inputIndex = 0; inputIndex < 64; ++inputIndex)
            sc.Input[inputIndex].Name = "";
        sc.Input[ChrisDOMStats::INPUT_MARKET_DATA_CHANNEL_SUFFIX].Name =
            "Market Data Channel Suffix (blank main, ES for ES DOM Lite)";
        sc.Input[ChrisDOMStats::INPUT_MARKET_DATA_CHANNEL_SUFFIX].SetString("");
        ChrisDOMStats::ApplyBridgeTradingSettings(sc);
        sc.FreeDLL = 0;
        return;
    }

    if (sc.LastCallToFunction)
    {
        ChrisDOMStats::BookSnapshot* shared =
            static_cast<ChrisDOMStats::BookSnapshot*>(
                sc.GetPersistentPointer(
                    ChrisDOMStats::PERSISTENT_MAPPING_VIEW));
        if (shared != nullptr)
            shared->Enabled = 0;
        ChrisDOMStats::BridgeSnapshot* bridge =
            static_cast<ChrisDOMStats::BridgeSnapshot*>(
                sc.GetPersistentPointer(
                    ChrisDOMStats::PERSISTENT_BRIDGE_VIEW));
        if (bridge != nullptr)
            bridge->SierraEnabled = 0;
        sc.DeleteACSChartDrawing(sc.ChartNumber, TOOL_DELETE_CHARTDRAWING,
            ChrisDOMStats::LINE_VERSION_LABEL);
        ChrisDOMStats::WorkingOrdersSnapshot* workingOrders =
            static_cast<ChrisDOMStats::WorkingOrdersSnapshot*>(
                sc.GetPersistentPointer(
                    ChrisDOMStats::PERSISTENT_WORKING_ORDERS_VIEW));
        if (workingOrders != nullptr)
            workingOrders->Header.Enabled = 0;
        ChrisDOMStats::TradeTapeSnapshot* tape =
            static_cast<ChrisDOMStats::TradeTapeSnapshot*>(
                sc.GetPersistentPointer(
                    ChrisDOMStats::PERSISTENT_TAPE_VIEW));
        if (tape != nullptr)
            tape->Enabled = 0;
        ChrisDOMStats::DisplayBubbleSnapshot* displayBubbles =
            static_cast<ChrisDOMStats::DisplayBubbleSnapshot*>(
                sc.GetPersistentPointer(
                    ChrisDOMStats::PERSISTENT_DISPLAY_BUBBLES_VIEW));
        if (displayBubbles != nullptr)
            displayBubbles->Count = 0;
        ChrisDOMStats::DeleteRuntimeState(sc);
        ChrisDOMStats::CloseDisplayBubblesMapping(sc);
        ChrisDOMStats::CloseTapeMapping(sc);
        ChrisDOMStats::CloseWorkingOrdersMapping(sc);
        ChrisDOMStats::CloseStatusMapping(sc);
        ChrisDOMStats::CloseCommandMapping(sc);
        ChrisDOMStats::CloseBridgeMapping(sc);
        ChrisDOMStats::CloseMapping(sc);
        return;
    }

    ChrisDOMStats::ApplyBridgeTradingSettings(sc);
    ChrisDOMStats::RuntimeState* runtimeState =
        ChrisDOMStats::EnsureRuntimeState(sc);
    if (sc.IsFullRecalculation)
        ChrisDOMStats::ResetRuntimeState(runtimeState);
    const bool marketDataOnlyChannel =
        ChrisDOMStats::HasMarketDataChannelSuffix(sc);
    if (!marketDataOnlyChannel)
    {
        ChrisDOMStats::PublishBridgeHeartbeat(sc);
        const bool orderBridgeEnabled = true;
        ChrisDOMStats::ProcessCommandRing(sc, runtimeState,
            orderBridgeEnabled);
        const bool manualOcoEnabled = true;
        ChrisDOMStats::ProcessManualBrackets(sc, runtimeState,
            manualOcoEnabled);
        ChrisDOMStats::PublishWorkingOrdersSnapshot(sc);
    }

    ChrisDOMStats::BookSnapshot* shared =
        ChrisDOMStats::EnsureMapping(sc);
    if (shared == nullptr)
        return;

    uint32_t seq = shared->Sequence + 1;
    if ((seq & 1U) == 0)
        ++seq;
    shared->Sequence = seq;
    MemoryBarrier();

    shared->LayoutVersion = ChrisDOMStats::LAYOUT_VERSION;
    shared->Enabled = 1;
    shared->ChartNumber = static_cast<uint32_t>(sc.ChartNumber);
    ++shared->UpdateCounter;
    shared->LastUpdateUnixMs = ChrisDOMStats::CurrentUnixMilliseconds();

    ChrisDOMStats::CopyPublishedSymbol(sc, shared->Symbol,
        sizeof(shared->Symbol));

    shared->TickSize = sc.TickSize > 0.0f
        ? static_cast<double>(sc.TickSize) : 0.25;
    const int lastIndex = sc.ArraySize > 0 ? sc.ArraySize - 1 : 0;
    shared->LastPrice = sc.ArraySize > 0
        ? static_cast<double>(sc.Close[lastIndex]) : 0.0;
    shared->Bid = static_cast<double>(sc.Bid);
    shared->Ask = static_cast<double>(sc.Ask);
    shared->PositionAvgPrice = 0.0;
    shared->PositionQty = 0;
    const SCString& tradeSymbol = sc.GetTradeSymbol();
    s_SCPositionData position;
    if (sc.GetTradePositionForSymbolAndAccount(position, tradeSymbol,
            sc.SelectedTradeAccount) > 0)
    {
        const int32_t roundedPositionQty = static_cast<int32_t>(std::floor(
            position.PositionQuantity
                + (position.PositionQuantity >= 0.0 ? 0.5 : -0.5)));
        if (roundedPositionQty != 0)
        {
            shared->PositionAvgPrice =
                static_cast<double>(position.AveragePrice);
            shared->PositionQty = roundedPositionQty;
        }
    }
    if (shared->PositionQty == 0)
    {
        shared->PositionAvgPrice = 0.0;
        shared->LastFillPriceTick = 0;
        shared->LastFillSide = 0;
        shared->LastFillCount = 0;
    }
    else
    {
        ChrisDOMStats::PublishLastFillMarker(sc, shared);
    }
    const double centerPrice = shared->LastPrice > 0.0
        ? shared->LastPrice
        : (shared->Bid > 0.0 && shared->Ask > 0.0
            ? (shared->Bid + shared->Ask) * 0.5 : shared->Bid);
    const int64_t centerTick = ChrisDOMStats::PriceToTick(
        centerPrice, shared->TickSize);
    const int halfLevels = ChrisDOMStats::MAX_LEVELS / 2;

    const int bidCount = sc.GetBidMarketDepthNumberOfLevels();
    const int askCount = sc.GetAskMarketDepthNumberOfLevels();
    shared->BidLevels = bidCount < ChrisDOMStats::MAX_LEVELS
        ? bidCount : ChrisDOMStats::MAX_LEVELS;
    shared->AskLevels = askCount < ChrisDOMStats::MAX_LEVELS
        ? askCount : ChrisDOMStats::MAX_LEVELS;

    for (int i = 0; i < ChrisDOMStats::MAX_LEVELS; ++i)
    {
        ChrisDOMStats::DepthLevel& row = shared->Levels[i];
        const int64_t priceTick = centerTick + halfLevels - i;
        row.Price = static_cast<double>(priceTick)
            * static_cast<double>(shared->TickSize);
        row.BidQty = 0.0;
        row.AskQty = 0.0;
        row.RecentBidQty = 0.0;
        row.RecentAskQty = 0.0;
        for (int tagIndex = 0;
            tagIndex < ChrisDOMStats::MBO_TAGS_PER_SIDE; ++tagIndex)
        {
            row.BidMboQty[tagIndex] = 0.0;
            row.AskMboQty[tagIndex] = 0.0;
        }
    }

    for (int i = 0; i < shared->BidLevels; ++i)
    {
        s_MarketDepthEntry bid;
        if (sc.GetBidMarketDepthEntryAtLevel(bid, i))
        {
            const int64_t priceTick = ChrisDOMStats::PriceToTick(
                bid.AdjustedPrice, shared->TickSize);
            ChrisDOMStats::AddDepthQuantityToRows(shared->Levels,
                centerTick, priceTick, false, bid.Quantity);
            if (i < ChrisDOMStats::MBO_SCAN_DEPTH_LEVELS_PER_SIDE
                && bid.Quantity >= ChrisDOMStats::MBO_MIN_ORDER_QTY)
            {
                ChrisDOMStats::ScanMboOrdersAtPrice(sc, shared->Levels,
                    centerTick, priceTick, false);
            }
        }
    }

    for (int i = 0; i < shared->AskLevels; ++i)
    {
        s_MarketDepthEntry ask;
        if (sc.GetAskMarketDepthEntryAtLevel(ask, i))
        {
            const int64_t priceTick = ChrisDOMStats::PriceToTick(
                ask.AdjustedPrice, shared->TickSize);
            ChrisDOMStats::AddDepthQuantityToRows(shared->Levels,
                centerTick, priceTick, true, ask.Quantity);
            if (i < ChrisDOMStats::MBO_SCAN_DEPTH_LEVELS_PER_SIDE
                && ask.Quantity >= ChrisDOMStats::MBO_MIN_ORDER_QTY)
            {
                ChrisDOMStats::ScanMboOrdersAtPrice(sc, shared->Levels,
                    centerTick, priceTick, true);
            }
        }
    }

    std::vector<ChrisDOMStats::TradeTapeSlot>& tapeTrades =
        runtimeState->TapeTradesScratch;
    ChrisDOMStats::BuildRecentTradeVolumeAndTape(sc, runtimeState,
        shared->Levels, centerTick, tapeTrades);
    const int tapePublishCount = static_cast<int>((std::min)(
        tapeTrades.size(),
        static_cast<size_t>(ChrisDOMStats::MAX_TAPE_TRADES)));
    const uint32_t tapeNewestSequence =
        tapePublishCount > 0 ? tapeTrades[0].Sequence : 0;
    const bool tapePayloadChanged =
        tapePublishCount != runtimeState->LastPublishedTapeCount
        || tapeNewestSequence
            != runtimeState->LastPublishedTapeNewestSequence;
    const int priorTapePublishCount =
        runtimeState->LastPublishedTapeCount;
    ChrisDOMStats::PublishTradeTape(sc, tapeTrades, shared->TickSize,
        shared->LastPrice, shared->Bid, shared->Ask,
        tapePayloadChanged, priorTapePublishCount);
    runtimeState->LastPublishedTapeCount = tapePublishCount;
    runtimeState->LastPublishedTapeNewestSequence = tapeNewestSequence;

    std::vector<ChrisDOMStats::DisplayBubbleSlot>& displayBubbles =
        runtimeState->DisplayBubblesScratch;
    ChrisDOMStats::BuildDisplayBubbleSlots(runtimeState, displayBubbles);
    const int displayBubbleCount = static_cast<int>((std::min)(
        displayBubbles.size(),
        static_cast<size_t>(ChrisDOMStats::MAX_DISPLAY_BUBBLES)));
    const uint32_t displayBubbleNewestSequence =
        displayBubbleCount > 0
            ? displayBubbles[displayBubbleCount - 1].Sequence : 0;
    const int priorDisplayBubbleCount =
        runtimeState->LastPublishedDisplayBubbleCount;
    ChrisDOMStats::PublishDisplayBubbles(sc, displayBubbles,
        true, priorDisplayBubbleCount);
    runtimeState->LastPublishedDisplayBubbleCount = displayBubbleCount;
    runtimeState->LastPublishedDisplayBubbleNewestSequence =
        displayBubbleNewestSequence;

    MemoryBarrier();
    shared->Sequence = seq + 1;
}

#undef SCDLLName

