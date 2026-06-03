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
        "BUILD_050_NO_INPUT_NO_LOG";
    static constexpr const char* MAPPING_NAME =
        "Local\\ChrisStudies_DOMStats_v4";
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
    static constexpr const char* ORDER_BRIDGE_LOG_PATH =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\domstats_sierra_order_bridge.log";
    static constexpr const char* TAPE_AUDIT_LOG_PATH =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\domstats_sierra_tape_audit.csv";
    static constexpr bool ORDER_BRIDGE_VERBOSE_LOGGING = false;
    static constexpr bool TAPE_AUDIT_LOGGING = false;
    static constexpr bool WORKING_ORDER_SNAPSHOT_DEBUG = false;
    static constexpr uint32_t LAYOUT_VERSION = 4;
    static constexpr uint32_t BRIDGE_LAYOUT_VERSION = 1;
    static constexpr int MAX_LEVELS = 500;
    static constexpr int HEADER_SIZE = 128;
    static constexpr int LEVEL_SIZE = 40;
    static constexpr int MAPPING_SIZE = HEADER_SIZE + MAX_LEVELS * LEVEL_SIZE;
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
    static constexpr int RECENT_TRADE_WINDOW_MS = 2500;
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
    static constexpr int PERSISTENT_VERSION_LABEL_INDEX = 101;
    static constexpr int PERSISTENT_VERSION_LABEL_SECOND = 102;
    static constexpr int INPUT_ENABLE_ORDER_BRIDGE_COMMANDS = 0;
    static constexpr int INPUT_ENABLE_MANUAL_OCO_BRACKETS = 1;
    static constexpr int LINE_VERSION_LABEL = 7385001;
    static constexpr const char* BRACKET_TAG_PREFIX = "DOMSTATS BRACKET";

    struct DepthLevel
    {
        double Price;
        double BidQty;
        double AskQty;
        double RecentBidQty;
        double RecentAskQty;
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
        std::unordered_map<int64_t, RecentVolumeBucket> RecentVolumeByTick;
        std::vector<TradeTapeSlot> TapeTradesScratch;
        std::vector<TrackedBracket> Brackets;
        int LastPublishedTapeCount;
        uint32_t LastPublishedTapeNewestSequence;
        int BracketFillCursorInitialized;
        int LastBracketFillCount;

        RuntimeState()
            : LastTimeSalesSequence(0),
              LatestTradeDateTimeMs(0),
              LatestTradeSystemUnixMs(0),
              RecentTrades(),
              RecentVolumeByTick(),
              TapeTradesScratch(),
              Brackets(),
              LastPublishedTapeCount(0),
              LastPublishedTapeNewestSequence(0),
              BracketFillCursorInitialized(0),
              LastBracketFillCount(0)
        {
            RecentVolumeByTick.reserve(RECENT_TRADE_SCAN_CAP);
            TapeTradesScratch.reserve(MAX_TAPE_TRADES);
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

    static_assert(sizeof(DepthLevel) == LEVEL_SIZE,
        "Depth level layout must stay 40 bytes.");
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
        state->RecentVolumeByTick.clear();
        state->TapeTradesScratch.clear();
        state->Brackets.clear();
        state->LastPublishedTapeCount = 0;
        state->LastPublishedTapeNewestSequence = 0;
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
        (void)line;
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

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, MAPPING_SIZE, MAPPING_NAME);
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

        HANDLE hMap = CreateFileMappingA(INVALID_HANDLE_VALUE, nullptr,
            PAGE_READWRITE, 0, TAPE_MAPPING_SIZE, TAPE_MAPPING_NAME);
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
        (void)sc;
        (void)cmd;
        (void)action;
        (void)qty;
        (void)price;
        (void)rc;
        (void)orderId;
        (void)note;
    }

    static void LogBracketEvent(SCStudyInterfaceRef sc, const char* eventName,
        const TrackedBracket& bracket, const char* note)
    {
        (void)sc;
        (void)eventName;
        (void)bracket;
        (void)note;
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
        if ((cmd.TargetTicks > 0 || cmd.StopTicks > 0)
            && !sc.GlobalTradeSimulationIsOn)
        {
            PublishStatus(statusRing, cmd, STATUS_REJECTED, 12, 0, 0.0,
                "TEST_OCO_REQUIRES_GLOBAL_SIM");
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
            CancelSierraAttachedChildrenForDomParent(sc, cmd,
                static_cast<int>(order.InternalOrderID));
            TrackBridgeParentBracket(sc, state, cmd, isBuy, order);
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
        name.Format("ChrisStudies_DOM_external Stats (%s)",
            ChrisDOMStats::BUILD);
        sc.GraphName = name;
        sc.StudyDescription =
            "LIVE-only DOM external feed for market depth, recent bid/ask "
            "tape, working orders, and DOM order commands.";
        sc.AutoLoop = 0;
        sc.GraphRegion = 0;
        sc.UpdateAlways = 1;
        sc.ChartUpdateIntervalInMilliseconds = 10;
        sc.UsesMarketDepthData = 1;
        for (int inputIndex = 0; inputIndex < 64; ++inputIndex)
            sc.Input[inputIndex].Name = "";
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
        ChrisDOMStats::DeleteRuntimeState(sc);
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
    ChrisDOMStats::PublishBridgeHeartbeat(sc);
    const bool orderBridgeEnabled = true;
    ChrisDOMStats::ProcessCommandRing(sc, runtimeState,
        orderBridgeEnabled);
    const bool manualOcoEnabled = true;
    ChrisDOMStats::ProcessManualBrackets(sc, runtimeState,
        manualOcoEnabled);
    ChrisDOMStats::PublishWorkingOrdersSnapshot(sc);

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

    MemoryBarrier();
    shared->Sequence = seq + 1;
}
