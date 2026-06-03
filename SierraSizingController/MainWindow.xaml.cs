using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

namespace SierraSizingController;

public partial class MainWindow : Window
{
    private enum PriceActionPanelMode
    {
        MergedBars,
        TimeSales
    }

    private enum DomAppMode
    {
        Full,
        EsDomLiteFollower
    }

    private const string AppBuild = "WPF_190_SCALE_CENTER_FOLLOWER";
    private const string MappingName = "Local\\ChrisStudies_OrderSizingController_v1";
    private const int LayoutVersion = 1;
    private const int SlotCount = 20;
    private const int HeaderSize = 128;
    private const int SlotSize = 32;
    private const int MappingSize = HeaderSize + SlotCount * SlotSize;
    private const string BridgeMappingName = "Local\\ChrisStudies_DOMBridge_v1";
    private const int BridgeLayoutVersion = 1;
    private const int BridgeMappingSize = 128;
    private const string CommandMappingName =
        "Local\\ChrisStudies_OrderBridge_CMD_v1";
    private const string StatusMappingName =
        "Local\\ChrisStudies_OrderBridge_STAT_v1";
    private const string WorkingOrdersMappingName =
        "Local\\ChrisStudies_OrderBridge_WORK_v1";
    private const int RingSlotCount = 64;
    private const int RingSlotMask = RingSlotCount - 1;
    private const int RingHeaderSize = 128;
    private const int RingSlotSize = 128;
    private const int RingMappingSize = RingHeaderSize + RingSlotCount * RingSlotSize;
    private const int WorkingOrdersLayoutVersion = 1;
    private const int WorkingOrdersHeaderSize = 128;
    private const int WorkingOrderSlotCount = 64;
    private const int WorkingOrderSlotSize = 32;
    private const int WorkingOrdersMappingSize = WorkingOrdersHeaderSize
        + WorkingOrderSlotCount * WorkingOrderSlotSize;
    private const int WorkingOrderFlagAttached = 1;
    private const int WorkingOrderFlagLimit = 2;
    private const int WorkingOrderFlagDomBracket = 4;
    private const uint CommandFlagStopOnly = 1;
    private const uint CmdNop = 0;
    private const uint CmdCancelAll = 1;
    private const uint CmdCancelOrder = 2;
    private const uint CmdFlatten = 3;
    private const uint CmdBuyLimit = 10;
    private const uint CmdSellLimit = 11;
    private const uint CmdMoveOrder = 20;
    private const uint CmdMoveLimitsDown = 30;
    private const uint CmdMoveLimitsUp = 31;
    private const double SimProbeOffsetPoints = 20.0;
    private const double LiveDragMoveMinMs = 15.0;
    private const double LiveButtonDebounceMs = 500.0;
    private const int DomColumnMoveHoldMs = 500;
    private const double DomColumnMoveHoldSlopPx = 6.0;
    private const double DomColumnMoveSwapSlopPx = 4.0;
    private const double RangeDragScalePerPixel = 0.0020;
    private const double RangeDragSnapPoints = 2.5;
    private const double RangeDragRepaintMinMs = 22.0;
    private const double MinDomRangePoints = 0.25;
    private const double MaxDomRangePoints = 10_000_000_000.0;
    private const int MaxVisibleLadderRows = 1201;
    private const int MaxGeneratedLadderRows = 6001;
    private const int EdgeScrollRecenterRows = 80;
    private const int OptimisticOrderMoveHoldMs = 1200;
    private const int WorkingOrdersEmptySnapshotGraceMs = 600;
    private const int SmartFollowNearRows = 3;
    private const int SmartFollowStackRows = 8;
    private static readonly bool EnableBridgeDiskLogging = true;
    private static readonly bool EnableMergePreviewVisualDebug = false;
    private static readonly bool ShowRawMergePreviewContext = false;
    private const string BookMappingName = "Local\\ChrisStudies_DOMStats_v6";
    private const string BookV5MappingName = "Local\\ChrisStudies_DOMStats_v5";
    private const string BookV4MappingName = "Local\\ChrisStudies_DOMStats_v4";
    private const string BookFallbackMappingName = "Local\\ChrisStudies_DOMStats_v3";
    private const string BookV2MappingName = "Local\\ChrisStudies_DOMStats_v2";
    private const string BookLegacyMappingName = "Local\\ChrisStudies_DOMStats_v1";
    private const string TapeMappingName = "Local\\ChrisStudies_DOMTape_v1";
    private const string LabelsMappingName = "Local\\ChrisStudies_DOMLabels_v1";
    private const string EtfLevelsMappingName =
        "Local\\ChrisStudies_DOMEtfLevels_v1";
    private const string LegacyQqqLevelsMappingName =
        "Local\\ChrisStudies_DOMQqqLevels_v1";
    private const string MarketStatsMappingName =
        "Local\\ChrisStudies_MarketStats_Link_v6";
    private const string DisplayBubblesMappingName =
        "Local\\ChrisStudies_DOMRecentTradesDisplay_v1";
    private const string ScaleLinkMappingName =
        "Local\\ChrisStudies_DOM_Link_v2";
    private const string FollowerControlMappingName =
        "Local\\ChrisStudies_DOMFollowerControl_v1";
    private const string ScalpAvgMappingName =
        "Local\\ChrisStudies_ScalpNewAvg_v1";
    private const int ScaleLinkLayoutVersion = 3;
    private const int ScaleLinkMappingSize = 400;
    private const int FollowerControlLayoutVersion = 2;
    private const int FollowerControlMappingSize = 256;
    private const long FollowerControlStaleMs = 3000;
    private const int BookLayoutVersion = 6;
    private const int BookV5LayoutVersion = 5;
    private const int BookV4LayoutVersion = 4;
    private const int BookFallbackLayoutVersion = 3;
    private const int BookV2LayoutVersion = 2;
    private const int BookLegacyLayoutVersion = 1;
    private const int TapeLayoutVersion = 1;
    private const int LabelsLayoutVersion = 1;
    private const int MarketStatsLayoutVersion = 6;
    private const int ScalpAvgLayoutVersion = 1;
    private const long ScalpAvgActiveStaleMs = 60000;
    private const int BookLevelCount = 500;
    private const int BookFallbackLevelCount = 500;
    private const int BookLegacyLevelCount = 20;
    private const int TapeTradeCount = 512;
    private const int BookHeaderSize = 128;
    private const int MboTagsPerSide = 4;
    private const int BookLevelSize = 104;
    private const int BookV5LevelSize = 56;
    private const int BookV4LevelSize = 40;
    private const int BookFallbackLevelSize = 48;
    private const int BookV2LevelSize = 32;
    private const int BookMappingSize = BookHeaderSize + BookLevelCount * BookLevelSize;
    private const int TapeHeaderSize = 128;
    private const int TapeTradeSlotSize = 64;
    private const int TapeMappingSize =
        TapeHeaderSize + TapeTradeCount * TapeTradeSlotSize;
    private const int LabelsHeaderSize = 128;
    private const int LabelSlotCount = 64;
    private const int LabelSlotSize = 64;
    private const int LabelsMappingSize =
        LabelsHeaderSize + LabelSlotCount * LabelSlotSize;
    private const int MarketStatsSlotCount = 7;
    private const int MarketStatsSlotSize = 648;
    private const int MarketStatsHeaderSize = 16;
    private const int MarketStatsMappingSize =
        MarketStatsHeaderSize + MarketStatsSlotCount * MarketStatsSlotSize;
    private const int DisplayBubblesLayoutVersion = 1;
    private const int DisplayBubbleCount = 256;
    private const int DisplayZoneCount = 32;
    private const int DisplayBubbleSlotSize = 64;
    private const int DisplayZoneSlotSize = 72;
    private const int DisplayBubblesHeaderSize = 128;
    private const int DisplayBubblesMappingSize = DisplayBubblesHeaderSize
        + DisplayBubbleCount * DisplayBubbleSlotSize
        + DisplayZoneCount * DisplayZoneSlotSize;
    private const int ScalpAvgHeaderSize = 256;
    private const int ScalpAvgStepCount = 64;
    private const int ScalpAvgStepSize = 64;
    private const int ScalpAvgMappingSize =
        ScalpAvgHeaderSize + ScalpAvgStepCount * ScalpAvgStepSize;
    private const double DefaultLadderRowHeight = 18.0;
    private const double SizerPanelWidth = 218.0;
    private const double CompactSizerPanelWidth = 76.0;
    private const double CompactWindowMinWidth = 790.0;
    private const double CollapsedWindowMinWidth = 706.0;
    private const double ExpandedWindowMinWidth = 930.0;
    private const double TapeColumnWidth = 54.0;
    private const double TapeBarInset = 2.0;
    private const double TapeBarMinWidth = 8.0;
    private const double PriceActionLiquidityStripWidth = 140.0;
    private const double PriceActionLiquidityGap = 10.0;
    private const double HighLiquidityClusterQty = 20.0;
    private const int RecentCellFadeBandMs = 500;
    private const int RecentCellFadeBands = 10;
    private const int RecentCellLifetimeMs =
        RecentCellFadeBandMs * RecentCellFadeBands;
    private const int RecentBidAskScaleWindowMs = 60000;
    private const int RecentBidAskScaleSampleCap = 240;
    private const double RecentBidAskBaselineMin = 3.0;
    private const double RecentBidAskFullWidthMultiplier = 2.0;
    private const int DepthChangeHoldMs = 2000;
    private const double DepthChangeMinQty = 3.0;
    private const double DepthAddAverageAlpha = 0.08;
    private const double RunningDeltaBaselineAlpha = 0.04;
    private const double RunningDeltaBaselineMin = 10.0;
    private const double RunningDeltaBaselineMax = 500.0;
    private const int FlowAlertWindowMs = 60000;
    private const int FlowAlertWarmupMs = 30000;
    private const int FlowAlertSampleMinMs = 250;
    private const int FlowAlertCooldownMs = 5000;
    private const double FlowAlertMinAverage = 1.0;
    private const int PriceActionBarSeconds = 5;
    private const int PriceActionMaxBars = 36;
    private const int PriceActionHistoryMs = 180000;
    private static readonly string PiperHelperPath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\ChrisTradingReviewCompanion\\ChrisPiperSpeak.exe";
    private static readonly string PiperHelperDirectory =
        "D:\\Sierra\\SierraChart\\ACS_Source\\ChrisTradingReviewCompanion";
    private static readonly bool ShowMockDepthWhenStale = false;
    private const double MockCenterPrice = 30320.00;
    private static readonly string SettingsDirectory = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SierraSizingController");
    private static readonly string DefaultPlanPath = System.IO.Path.Combine(
        SettingsDirectory, "default-plan.txt");
    private static readonly string OcoPresetPath = System.IO.Path.Combine(
        SettingsDirectory, "oco-preset.txt");
    private static readonly string WpfTapeAuditPath =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\dom_wpf_tape_audit.csv";
    private static readonly bool EnableTapeAuditLogging = true;
    private static readonly string WpfMarketStatsAuditPath =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\dom_wpf_market_stats_audit.csv";
    private static readonly bool EnableMarketStatsAuditLogging = true;
    private static readonly string BridgeLogPath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\chris_dom_wpf_order_bridge.log";
    private string DomColumnLayoutPath => System.IO.Path.Combine(
        SettingsDirectory,
        IsLiteFollowerMode
            ? $"dom-columns-{MappingSuffixForFileName()}-lite-v1.txt"
            : "dom-columns-v1.txt");
    private static readonly string TradeJournalPath =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\dom_trade_journal.csv";
    private static readonly string TradeJournalCurrentPath =
        "C:\\Users\\Chris\\OneDrive\\Documents\\Copy Trading Study and Receiver Study\\dom_trade_journal_current.txt";
    private static readonly string MergePreviewMainPath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview.txt";
    private static readonly string MergePreviewEsPath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\merge_preview_ES.txt";
    private static readonly string MergePreviewReadLogPath =
        System.IO.Path.Combine(SettingsDirectory, "merge-preview-read-log.txt");
    private static readonly string MergePreviewRenderLogPath =
        System.IO.Path.Combine(SettingsDirectory,
            "merge-preview-render-log.txt");
    private static readonly string SierraShowStatePath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\logs\\ChrisStudies_TestDOM_Chart\\show_state_current.txt";
    private static readonly string CombinedHandoffLogPath =
        "D:\\Sierra\\SierraChart\\ACS_Source\\CHRIS_DOM_SIERRA_HANDOFF_CURRENT.txt";

    private readonly List<SizeLevel> _levels = new();
    private readonly List<Border> _sizeCells = new();
    private readonly List<TextBlock> _sizeTexts = new();
    private readonly List<Border> _successionCells = new();
    private readonly List<TextBlock> _successionTexts = new();
    private readonly List<Border> _targetCells = new();
    private readonly List<TextBlock> _targetTexts = new();
    private readonly List<Button> _compactSizeButtons = new();
    private readonly List<TextBlock> _ladderDeltaTexts = new();
    private readonly List<Border> _ladderDeltaBars = new();
    private readonly List<TextBlock> _ladderLabelTexts = new();
    private readonly List<Border> _ladderLabelCells = new();
    private readonly List<TextBlock> _ladderQqqTexts = new();
    private readonly List<Border> _ladderQqqCells = new();
    private readonly List<TextBlock> _ladderMarketStatsTexts = new();
    private readonly List<Border> _ladderMarketStatsCells = new();
    private readonly Dictionary<DomColumnId, Canvas> _marketStatsOverlayCanvases =
        new();
    private readonly List<TextBlock> _ladderPnlTexts = new();
    private readonly List<Border> _ladderPnlCells = new();
    private readonly List<TextBlock> _ladderBidQtyTexts = new();
    private readonly List<TextBlock> _ladderPriceTexts = new();
    private readonly List<TextBlock> _ladderRecentBidTexts = new();
    private readonly List<TextBlock> _ladderRecentAskTexts = new();
    private readonly List<Border> _ladderRecentBidBars = new();
    private readonly List<Border> _ladderRecentAskBars = new();
    private readonly List<TextBlock> _ladderAskQtyTexts = new();
    private readonly List<Border> _ladderBidOrderMarkers = new();
    private readonly List<TextBlock> _ladderBidOrderTexts = new();
    private readonly List<Border> _ladderAskOrderMarkers = new();
    private readonly List<TextBlock> _ladderAskOrderTexts = new();
    private readonly List<Border> _ladderBidAddMarkers = new();
    private readonly List<TextBlock> _ladderBidAddTexts = new();
    private readonly List<Border> _ladderAskAddMarkers = new();
    private readonly List<TextBlock> _ladderAskAddTexts = new();
    private readonly List<Border> _ladderDeltaCells = new();
    private readonly List<Border> _ladderBidCells = new();
    private readonly List<Border> _ladderPriceCells = new();
    private readonly List<Border> _ladderRecentBidCells = new();
    private readonly List<Border> _ladderRecentAskCells = new();
    private readonly List<Border> _ladderAskCells = new();
    private readonly List<Border> _ladderRowLines = new();
    private readonly List<double> _ladderPrices = new();
    private readonly List<HeaderOption> _headerOptions = new();
    private readonly List<Button> _optionButtons = new();
    private readonly List<TextBlock> _ladderTapeTexts = new();
    private readonly List<Border> _ladderTapeBars = new();
    private readonly List<Border> _ladderTapeCells = new();
    private readonly List<DomColumnLayout> _domColumns = new();
    private readonly DispatcherTimer _publishTimer = new();
    private readonly DispatcherTimer _successionHoldTimer = new();
    private readonly DispatcherTimer _targetHoldTimer = new();
    private readonly DispatcherTimer _orderCancelHoldTimer = new();
    private readonly DispatcherTimer _domColumnMoveHoldTimer = new();
    private readonly Random _mockRandom = new(1107);
    private readonly Dictionary<long, double> _mockRecentBidByTick = new();
    private readonly Dictionary<long, double> _mockRecentAskByTick = new();
    private readonly Dictionary<long, double> _depthBidByTick = new();
    private readonly Dictionary<long, double> _depthAskByTick = new();
    private readonly Dictionary<long, double> _depthRecentBidByTick = new();
    private readonly Dictionary<long, double> _depthRecentAskByTick = new();
    private readonly Dictionary<long, double> _depthBidMboByTick = new();
    private readonly Dictionary<long, double> _depthAskMboByTick = new();
    private readonly Dictionary<long, List<double>> _depthBidMboOrdersByTick =
        new();
    private readonly Dictionary<long, List<double>> _depthAskMboOrdersByTick =
        new();
    private readonly Dictionary<long, double> _depthBidStackByTick = new();
    private readonly Dictionary<long, double> _depthAskStackByTick = new();
    private readonly Dictionary<long, double> _depthBidPullByTick = new();
    private readonly Dictionary<long, double> _depthAskPullByTick = new();
    private readonly Dictionary<long, DepthChangeEvent> _depthBidStackEvents =
        new();
    private readonly Dictionary<long, DepthChangeEvent> _depthAskStackEvents =
        new();
    private readonly Dictionary<long, DepthChangeEvent> _depthBidPullEvents =
        new();
    private readonly Dictionary<long, DepthChangeEvent> _depthAskPullEvents =
        new();
    private readonly Dictionary<long, double> _previousDepthBidByTick = new();
    private readonly Dictionary<long, double> _previousDepthAskByTick = new();
    private readonly Dictionary<long, List<DomLevelLabel>> _labelsByTick =
        new();
    private readonly Dictionary<long, List<DomLevelLabel>> _qqqLevelsByTick =
        new();
    private readonly Dictionary<long, TapeBucket> _tapeByTick = new();
    private readonly Dictionary<long, TapeBucket> _nextTapeByTick = new();
    private readonly Dictionary<long, double> _runningDeltaByTick = new();
    private readonly Dictionary<long, double> _pendingRunningDeltaByTick = new();
    private readonly Dictionary<long, TapeBucket> _recentTapeByTick = new();
    private readonly Queue<FlowAlertSample> _flowAlertSamples = new();
    private readonly Dictionary<uint, TapePrint> _priceActionTapeBySequence = new();
    private readonly List<TapePrint> _priceActionPrintScratch = new();
    private readonly List<TapePrint> _priceActionRawPrintScratch = new();
    private readonly List<DisplayBubblePrint> _displayBubbleScratch = new();
    private readonly List<DisplayZoneSnapshot> _displayZoneScratch = new();
    private readonly List<FiveSecondBar> _priceActionBars = new();
    private readonly HashSet<uint> _loggedTapeReadSequences = new();
    private readonly HashSet<uint> _loggedTapeDrawSequences = new();
    private readonly Dictionary<long, WorkingOrderMarker> _workingOrders = new();
    private readonly Dictionary<long, OptimisticOrderMove> _optimisticOrderMoves =
        new();
    private readonly List<TradeJournalEntry> _completedTradeJournalEntries =
        new();
    private readonly MockMarketGenerator _mockMarket = new(rngSeed: 1107,
        startPrice: MockCenterPrice);

    private MemoryMappedFile? _mapping;
    private MemoryMappedViewAccessor? _accessor;
    private MemoryMappedFile? _bridgeMapping;
    private MemoryMappedViewAccessor? _bridgeAccessor;
    private MemoryMappedFile? _commandMapping;
    private MemoryMappedViewAccessor? _commandAccessor;
    private MemoryMappedFile? _statusMapping;
    private MemoryMappedViewAccessor? _statusAccessor;
    private MemoryMappedFile? _workingOrdersMapping;
    private MemoryMappedViewAccessor? _workingOrdersAccessor;
    private MemoryMappedFile? _bookMapping;
    private MemoryMappedViewAccessor? _bookAccessor;
    private MemoryMappedFile? _tapeMapping;
    private MemoryMappedViewAccessor? _tapeAccessor;
    private MemoryMappedFile? _labelsMapping;
    private MemoryMappedViewAccessor? _labelsAccessor;
    private string _labelsOpenedMappingName = "";
    private MemoryMappedFile? _qqqLevelsMapping;
    private MemoryMappedViewAccessor? _qqqLevelsAccessor;
    private string _qqqLevelsOpenedMappingName = "";
    private MemoryMappedFile? _marketStatsMapping;
    private MemoryMappedViewAccessor? _marketStatsAccessor;
    private MemoryMappedFile? _displayBubblesMapping;
    private MemoryMappedViewAccessor? _displayBubblesAccessor;
    private MemoryMappedFile? _scaleLinkMapping;
    private MemoryMappedViewAccessor? _scaleLinkAccessor;
    private MemoryMappedFile? _followerControlMapping;
    private MemoryMappedViewAccessor? _followerControlAccessor;
    private MemoryMappedFile? _scalpAvgMapping;
    private MemoryMappedViewAccessor? _scalpAvgAccessor;
    private DomAppMode _appMode = DomAppMode.Full;
    private string _marketDataChannelSuffix = "";
    private string _windowDisplayName = "CHRIS DOM";
    private uint _leaderResetCommandId;
    private uint _leaderRecenterCommandId;
    private uint _leaderViewCommandId;
    private uint _lastFollowerResetCommandId;
    private uint _lastFollowerRecenterCommandId;
    private uint _lastFollowerViewCommandId;
    private bool _followerControlFresh;
    private bool _followerViewApplyPending;
    private bool _followerCenterScrollPending;
    private bool _leaderFollowerCenterSnapshotActive;
    private double _leaderFollowerCenterSnapshotPrice;
    private double _followerLeaderPrice;
    private double _followerLeaderCenter;
    private double _followerLeaderRange;
    private string _followerLeaderSymbol = "";
    private long _followerLeaderUnixMs;
    private ulong _scaleLinkUpdateCounter;
    private ulong _followerControlUpdateCounter;
    private int _bookMappedLevelCount = BookLevelCount;
    private int _bookMappedLayoutVersion = BookLayoutVersion;
    private int _bookMappedLevelSize = BookLevelSize;
    private bool _narrowFiveWideMode = true;
    private int _selectedIndex;
    private int _activeSequencePosition;
    private int _successionHoldIndex = -1;
    private bool _successionHoldCleared;
    private int _targetHoldIndex = -1;
    private bool _targetHoldCleared;
    private int _remainingForSelected = 1;
    private uint _sequence;
    private ulong _updateCounter;
    private long _appBridgeHeartbeat;
    private long _lastSierraBridgeHeartbeat = -1;
    private long _lastSierraBridgeUnixMs;
    private string _lastMergePreviewReadStatus = "";
    private string _lastMergePreviewLogKey = "";
    private long _lastMergePreviewLogUnixMs;
    private string _lastMergePreviewRenderLogKey = "";
    private long _lastMergePreviewRenderLogUnixMs;
    private readonly Dictionary<int, long> _lastMarketStatsAuditBySource =
        new();
    private bool _priceActionScrollRefreshPending;
    private bool _sierraGlobalSimulation;
    private bool? _lastAppliedSimulationSkin;
    private int _confirmedWorkingOrderCount;
    private long _lastWorkingOrdersUnixMs;
    private long _lastNonEmptyWorkingOrdersSeenMs;
    private long _emptyWorkingOrdersFirstSeenMs;
    private bool _workingOrdersFeedTrusted;
    private ulong _nextProbeCommandId = 1;
    private ulong _lastProbeCommandId;
    private long _lastProbeSentMs;
    private double _lastProbeRoundTripMs = -1.0;
    private string _lastProbeStatus = "";
    private string _lastOrderBridgeStatus = "";
    private long _lastFlatCancelCommandMs;
    private string _lastBookSymbol = "";
    private double _lastBookBid;
    private double _lastBookAsk;
    private double _lastBookTickSize = 0.25;
    private double _lastJournalMarkPrice;
    private double _positionAvgPrice;
    private int _positionQty;
    private double _lastFillPrice;
    private int _lastFillSide;
    private TradeJournalEntry? _openTradeJournalEntry;
    private TradeJournalWindow? _tradeJournalWindow;
    private TradeInsightsWindow? _tradeInsightsWindow;
    private long _nextTradeJournalId = 1;
    private long _lastTradeJournalSnapshotWriteMs;
    private long _lastTapeUnixMs;
    private long _lastBookAgeMs = -1;
    private long _lastPerfTextUpdateMs;
    private long _latestTapeDateTimeMs;
    private int _lastTapeCount;
    private int _lastTapeHeaderCount = -1;
    private uint _lastTapeSequence;
    private uint _lastRunningDeltaTapeSequence;
    private bool _runningDeltaResetPending;
    private double _runningDeltaScaleBaseline = 25.0;
    private double _runningDeltaBuyVolume;
    private double _runningDeltaSellVolume;
    private readonly Queue<RecentBidAskScaleSample> _recentBidAskScaleSamples = new();
    private double _recentBidAskScaleBaseline = 12.0;
    private uint _resetCommandId;
    private uint _selectionCommandId;
    private uint _entryCommandId;
    private int _entryCommandSide;
    private int _ladderRows;
    private double _ladderRowHeight = DefaultLadderRowHeight;
    private double _lastLadderCenter;
    private double _manualLadderCenter;
    private int _activeLadderRowTicks = 4;
    private bool _ladderInitialized;
    private bool _sizerPanelVisible = true;
    private bool _sizerOptionsExpanded;
    private bool _forceMockRecentTapeOverlay = false;
    private bool _mockMarketMode = false;
    private bool _mergePreviewLadderFallbackActive;
    private PriceActionPanelMode _priceActionPanelMode =
        PriceActionPanelMode.MergedBars;
    private bool _depthStackingReady;
    private string _depthStackingSymbol = "";
    private double _depthStackingTickSize;
    private double _depthBidAddAverage = DepthChangeMinQty;
    private double _depthAskAddAverage = DepthChangeMinQty;
    private double _lastMergePreviewLadderCenter;
    private bool _showPositionSize = true;
    private int _optionIndex = 0;
    private int _lastHeaderOptionClickIndex = -1;
    private long _lastHeaderOptionClickMs;
    private long _mockCenterTick = PriceToTick(MockCenterPrice, 0.25);
    private long _mockLastTradeTick = PriceToTick(MockCenterPrice, 0.25);
    private int _mockDirection = 1;
    private DateTime _lastMockUpdate = DateTime.MinValue;
    private int _ticksPerRow = 4;
    private double _rangePoints = 50.0;
    private double _stopPoints = 10.0;
    private bool _ocoManagerEnabled = true;
    private string _ocoMode = "STOP";
    private long _hoverPriceTick = long.MinValue;
    private int _hoverLookDirection = -1;
    private DomColumnId? _hoverColumnId;
    private bool _rangeDragActive;
    private double _rangeDragStartScreenY;
    private double _rangeDragStartPoints;
    private Popup? _rangeDragPopup;
    private TextBlock? _rangeDragPopupText;
    private long _rangeDragLastPaintTimestamp;
    private double _rangeDragLastPaintPoints;
    private bool _domColumnResizeActive;
    private int _domColumnResizeIndex = -1;
    private int _domColumnResizeTargetIndex = -1;
    private bool _domColumnResizeFromLeftEdge;
    private bool _domColumnResizeMovesWindowEdge;
    private double _domColumnResizeStartScreenX;
    private double _domColumnResizeStartWidth;
    private double _domColumnResizeStartWindowWidth;
    private double _domColumnResizePendingWidth;
    private bool _domColumnResizeFramePending;
    private bool _domColumnMoveHoldPending;
    private bool _domColumnMoveActive;
    private bool _domColumnMoveMoved;
    private DomColumnId _domColumnMoveId;
    private int _domColumnMoveStartIndex = -1;
    private int _domColumnMoveCurrentIndex = -1;
    private Point _domColumnMoveStartScreenPoint;
    private FrameworkElement? _domColumnMoveStartElement;
    private Border? _domColumnMoveHeaderHighlight;
    private Border? _domColumnMoveBodyHighlight;
    private bool _orderDragActive;
    private bool _orderCancelHoldActive;
    private long _orderCancelHoldOrderId;
    private Point _orderCancelHoldStartPoint;
    private long _dragOrderId;
    private bool _dragOrderIsBuy;
    private double _dragOriginalPrice;
    private double _dragLastSentPrice;
    private long _dragLastSentTimestamp;
    private long _lastLiveButtonTimestamp;
    private bool _lastLiveButtonWasBuy;
    private long _lastFlowAlertSampleMs;
    private long _lastFlowAlertSpeakMs;
    private string _lastVoiceAlertStatus = "";
    private readonly DomRenderMetrics _renderMetrics = new();
    private RowRenderState[] _stagedRows = Array.Empty<RowRenderState>();
    private RowRenderState[] _rowStates = Array.Empty<RowRenderState>();
    private bool[] _rowStateValid = Array.Empty<bool>();
    private TapeBucket[] _paintTapeBuckets = Array.Empty<TapeBucket>();
    private bool[] _paintBidHighRows = Array.Empty<bool>();
    private bool[] _paintAskHighRows = Array.Empty<bool>();
    private bool[] _paintBidClusterRows = Array.Empty<bool>();
    private bool[] _paintAskClusterRows = Array.Empty<bool>();
    private bool _rowDiffEnabled = true;

    public MainWindow()
    {
        ConfigureFromCommandLine();
        InitializeComponent();
        ApplyModeBeforeBuild();
        InitializeLevels();
        InitializeDomColumns();
        RegisterCompactSizeButtons();
        BuildLadder();
        BuildDepthGrid();
        BuildOptionCarousel();
        ApplyModeChrome();
        RefreshSoundToggleState();
        ApplySimulationSkin();
        AddHandler(Keyboard.PreviewKeyDownEvent,
            new KeyEventHandler(MainWindow_PreviewKeyDown), true);
        AddHandler(Keyboard.KeyDownEvent,
            new KeyEventHandler(MainWindow_KeyDown), true);
        Loaded += (_, _) => Focus();
        PreviewMouseLeftButtonDown += (_, _) => Focus();
        MouseEnter += (_, _) => Focus();
        PreviewMouseMove += DomColumnMove_WindowMouseMove;
        PreviewMouseLeftButtonUp += DomColumnMove_WindowMouseLeftButtonUp;
        DepthGrid.MouseLeave += (_, _) =>
        {
            _hoverPriceTick = long.MinValue;
            _hoverLookDirection = -1;
            _hoverColumnId = null;
            RefreshDepth();
        };
        DepthGrid.PreviewMouseLeftButtonDown += DepthGrid_RangeDragStart;
        DepthGrid.PreviewMouseMove += DepthGrid_RangeDragMove;
        DepthGrid.PreviewMouseLeftButtonUp += DepthGrid_RangeDragEnd;
        DepthGrid.PreviewMouseRightButtonDown += DepthGrid_OrderRightClickCancel;
        DepthGrid.PreviewMouseRightButtonUp += DepthGrid_OrderRightClickRelease;
        DepthGrid.PreviewMouseWheel += DepthGrid_RangeMouseWheel;
        DepthScroll.PreviewMouseLeftButtonDown += DepthGrid_RangeDragStart;
        DepthScroll.PreviewMouseMove += DepthGrid_RangeDragMove;
        DepthScroll.PreviewMouseLeftButtonUp += DepthGrid_RangeDragEnd;
        DepthScroll.PreviewMouseWheel += DepthGrid_RangeMouseWheel;
        PriceActionCanvas.PreviewMouseWheel += PriceActionCanvas_MouseWheel;
        OpenSharedMemory();
        LoadDefaultPlan();
        LoadSavedOcoPreset();
        LoadTradeJournal();
        RefreshUi();
        RefreshOcoManagerUi();
        ApplyWindowSizeForMode();

        _publishTimer.Interval = TimeSpan.FromMilliseconds(20);
        _publishTimer.Tick += (_, _) =>
        {
            if (IsLiteFollowerMode)
            {
                ReadFollowerControlSnapshot();
            }
            else
            {
                Publish();
                PublishBridgeHeartbeat();
                PublishCommandProbe();
                DrainStatusProbe();
                ReadWorkingOrdersSnapshot();
            }
            RefreshDepth();
            EnsureMergePreviewVisibleFallback();
        };
        _publishTimer.Start();

        _successionHoldTimer.Interval = TimeSpan.FromSeconds(3);
        _successionHoldTimer.Tick += SuccessionHoldTimer_Tick;

        _targetHoldTimer.Interval = TimeSpan.FromSeconds(3);
        _targetHoldTimer.Tick += TargetHoldTimer_Tick;

        _orderCancelHoldTimer.Interval = TimeSpan.FromMilliseconds(500);
        _orderCancelHoldTimer.Tick += OrderCancelHoldTimer_Tick;

        _domColumnMoveHoldTimer.Interval =
            TimeSpan.FromMilliseconds(DomColumnMoveHoldMs);
        _domColumnMoveHoldTimer.Tick += DomColumnMoveHoldTimer_Tick;
    }

    private bool IsLiteFollowerMode =>
        _appMode == DomAppMode.EsDomLiteFollower;

    private void ConfigureFromCommandLine()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 1; i < args.Length; ++i)
        {
            string arg = args[i].Trim();
            if (arg.Equals("--es-lite", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("--lite", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("--follower", StringComparison.OrdinalIgnoreCase))
            {
                _appMode = DomAppMode.EsDomLiteFollower;
                continue;
            }

            if (arg.StartsWith("--channel=", StringComparison.OrdinalIgnoreCase)
                || arg.StartsWith("--suffix=", StringComparison.OrdinalIgnoreCase))
            {
                int equals = arg.IndexOf('=');
                _marketDataChannelSuffix =
                    SanitizeMappingSuffix(arg[(equals + 1)..]);
                continue;
            }

            if ((arg.Equals("--channel", StringComparison.OrdinalIgnoreCase)
                    || arg.Equals("--suffix", StringComparison.OrdinalIgnoreCase))
                && i + 1 < args.Length)
            {
                _marketDataChannelSuffix =
                    SanitizeMappingSuffix(args[++i]);
            }
        }

        if (IsLiteFollowerMode)
        {
            if (string.IsNullOrWhiteSpace(_marketDataChannelSuffix))
                _marketDataChannelSuffix = "ES";
            _windowDisplayName = "ES DOM Lite";
        }
    }

    private void ApplyModeBeforeBuild()
    {
        if (!IsLiteFollowerMode)
            return;

        _sizerPanelVisible = false;
        _sizerOptionsExpanded = false;
        _ocoManagerEnabled = false;
        _ticksPerRow = 1;
        TicksPerRowBox.Text = "1";
    }

    private void ApplyModeChrome()
    {
        if (!IsLiteFollowerMode)
            return;

        Title = $"{_windowDisplayName} [{AppBuild}]";
        FlatCancelOrdersToggle.Visibility = Visibility.Collapsed;
        OptionCarouselPanel.Visibility = Visibility.Collapsed;
        SizerRestoreButton.Visibility = Visibility.Collapsed;
        OrderArmToggle.Visibility = Visibility.Collapsed;
        SimModeIndicator.Visibility = Visibility.Collapsed;
        DepthStatusText.Text = $"{_windowDisplayName} waiting";
        DepthPanelColumn.MinWidth = 250;
        PriceActionColumn.MinWidth = 310;
    }

    private static string SanitizeMappingSuffix(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";

        StringBuilder clean = new();
        foreach (char raw in value.Trim())
        {
            char c = char.ToUpperInvariant(raw);
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                clean.Append(c);
            else if (c == '_' && clean.Length > 0)
                clean.Append(c);

            if (clean.Length >= 24)
                break;
        }
        return clean.ToString().Trim('_');
    }

    private string MappingSuffixForFileName()
    {
        string suffix = SanitizeMappingSuffix(_marketDataChannelSuffix);
        return suffix.Length > 0 ? suffix.ToLowerInvariant() : "main";
    }

    private string ChannelMappingName(string baseName)
    {
        string suffix = SanitizeMappingSuffix(_marketDataChannelSuffix);
        return suffix.Length == 0 ? baseName : $"{baseName}_{suffix}";
    }

    private string MergePreviewPathForMode()
    {
        return IsLiteFollowerMode ? MergePreviewEsPath : MergePreviewMainPath;
    }

    private sealed class WorkingOrderMarker
    {
        public long OrderId { get; init; }
        public bool IsBuy { get; init; }
        public int Qty { get; set; } = 1;
        public double Price { get; set; }
        public bool IsAttached { get; init; }
        public bool IsLimit { get; init; }
        public bool IsDomBracket { get; init; }
    }

    private sealed class OptimisticOrderMove
    {
        public double Price { get; init; }
        public long ExpiresUnixMs { get; init; }
    }

    private readonly struct FlowAlertSample
    {
        public FlowAlertSample(long unixMs, double netDelta)
        {
            UnixMs = unixMs;
            NetDelta = netDelta;
        }

        public long UnixMs { get; }
        public double NetDelta { get; }
    }

    private enum DomColumnId
    {
        Delta,
        Pnl,
        MarketStats1m,
        MarketStats5m,
        MarketStats15m,
        MarketStats30m,
        MarketStats60m,
        Labels,
        Qqq,
        Price,
        Bid,
        RecentBid,
        RecentAsk,
        Ask,
        Tape
    }

    private static readonly DomColumnId[] MarketStatsColumnIds =
    {
        DomColumnId.MarketStats1m,
        DomColumnId.MarketStats5m,
        DomColumnId.MarketStats15m,
        DomColumnId.MarketStats30m,
        DomColumnId.MarketStats60m
    };

    private sealed class DomColumnLayout
    {
        public DomColumnLayout(DomColumnId id, string label, double width,
            double minWidth, bool visible)
        {
            Id = id;
            Label = label;
            Width = width;
            MinWidth = minWidth;
            Visible = visible;
        }

        public DomColumnId Id { get; }
        public string Label { get; }
        public double Width { get; set; }
        public double MinWidth { get; }
        public bool Visible { get; set; }
    }

    private readonly struct DomLevelLabel
    {
        public DomLevelLabel(double price, string text, int kind,
            int strength, int colorRgb)
        {
            Price = price;
            Text = text;
            Kind = kind;
            Strength = strength;
            ColorRgb = colorRgb;
        }

        public double Price { get; }
        public string Text { get; }
        public int Kind { get; }
        public int Strength { get; }
        public int ColorRgb { get; }
    }

    private sealed class ScalpAvgSnapshot
    {
        public string Symbol { get; init; } = "";
        public double EffectiveAvgPrice { get; init; }
        public double GrossAvgPrice { get; init; }
        public double CoreAvgPrice { get; init; }
        public double BankedCreditCurrency { get; init; }
        public int SyntheticSignedQty { get; init; }
        public int SierraSignedQty { get; init; }
        public int CoreQty { get; init; }
        public int OpenScalpQty { get; init; }
        public bool FallbackUnverified { get; init; }
        public bool SyncMismatch { get; init; }
        public List<ScalpAvgStep> Steps { get; } = new();
    }

    private readonly record struct ScalpAvgStep(
        long TimeUnixMs,
        double EffectiveAvgPrice,
        double GrossAvgPrice,
        double CoreAvgPrice,
        double BankedCreditCurrency,
        int SyntheticSignedQty,
        int CoreQty,
        int OpenScalpQty,
        uint FillIndex,
        uint Flags);

    private readonly struct MarketStatsRow
    {
        public MarketStatsRow(int sourceSeconds, string label, double rangeMean,
            double rangePlus1, double rangePlus2, double upsideMean,
            double upsidePlus1, double upsidePlus2, double downsideMean,
            double downsidePlus1, double downsidePlus2,
            double netDeltaMean, double netDeltaPlus1, double netDeltaPlus2,
            double buyingMean, double buyingPlus1, double buyingPlus2,
            double sellingMean, double sellingPlus1, double sellingPlus2,
            double rangeMiddle, double rangeTop10, double rangeTop5,
            double rangeTop3, double upsideMiddle, double upsideTop10,
            double upsideTop5, double upsideTop3, double downsideMiddle,
            double downsideTop10, double downsideTop5, double downsideTop3,
            double currentOpen, int currentOpenStatus, int perBarCount,
            bool isFresh)
        {
            SourceSeconds = sourceSeconds;
            Label = label;
            RangeMean = rangeMean;
            RangePlus1 = rangePlus1;
            RangePlus2 = rangePlus2;
            UpsideMean = upsideMean;
            UpsidePlus1 = upsidePlus1;
            UpsidePlus2 = upsidePlus2;
            DownsideMean = downsideMean;
            DownsidePlus1 = downsidePlus1;
            DownsidePlus2 = downsidePlus2;
            NetDeltaMean = netDeltaMean;
            NetDeltaPlus1 = netDeltaPlus1;
            NetDeltaPlus2 = netDeltaPlus2;
            BuyingMean = buyingMean;
            BuyingPlus1 = buyingPlus1;
            BuyingPlus2 = buyingPlus2;
            SellingMean = sellingMean;
            SellingPlus1 = sellingPlus1;
            SellingPlus2 = sellingPlus2;
            RangeMiddle = rangeMiddle;
            RangeTop10 = rangeTop10;
            RangeTop5 = rangeTop5;
            RangeTop3 = rangeTop3;
            UpsideMiddle = upsideMiddle;
            UpsideTop10 = upsideTop10;
            UpsideTop5 = upsideTop5;
            UpsideTop3 = upsideTop3;
            DownsideMiddle = downsideMiddle;
            DownsideTop10 = downsideTop10;
            DownsideTop5 = downsideTop5;
            DownsideTop3 = downsideTop3;
            CurrentOpen = currentOpen;
            CurrentOpenStatus = currentOpenStatus;
            PerBarCount = perBarCount;
            IsFresh = isFresh;
        }

        public int SourceSeconds { get; }
        public string Label { get; }
        public double RangeMean { get; }
        public double RangePlus1 { get; }
        public double RangePlus2 { get; }
        public double UpsideMean { get; }
        public double UpsidePlus1 { get; }
        public double UpsidePlus2 { get; }
        public double DownsideMean { get; }
        public double DownsidePlus1 { get; }
        public double DownsidePlus2 { get; }
        public double NetDeltaMean { get; }
        public double NetDeltaPlus1 { get; }
        public double NetDeltaPlus2 { get; }
        public double BuyingMean { get; }
        public double BuyingPlus1 { get; }
        public double BuyingPlus2 { get; }
        public double SellingMean { get; }
        public double SellingPlus1 { get; }
        public double SellingPlus2 { get; }
        public double RangeMiddle { get; }
        public double RangeTop10 { get; }
        public double RangeTop5 { get; }
        public double RangeTop3 { get; }
        public double UpsideMiddle { get; }
        public double UpsideTop10 { get; }
        public double UpsideTop5 { get; }
        public double UpsideTop3 { get; }
        public double DownsideMiddle { get; }
        public double DownsideTop10 { get; }
        public double DownsideTop5 { get; }
        public double DownsideTop3 { get; }
        public double CurrentOpen { get; }
        public int CurrentOpenStatus { get; }
        public int PerBarCount { get; }
        public bool IsFresh { get; }
    }

    private struct TapeBucket
    {
        public double BuyVolume;
        public double SellVolume;
        public double LastVolume;
        public int LastSide;
        public long LastDateTimeMs;
        public uint LastSequence;
        public long LastBuyDateTimeMs;
        public long LastSellDateTimeMs;
        public uint LastBuySequence;
        public uint LastSellSequence;
        public int PrintCount;
    }

    private readonly struct TapePrint
    {
        public TapePrint(uint sequence, int side, double price, double volume,
            long dateTimeMs, uint numberOfTrades, int unbundled)
        {
            Sequence = sequence;
            Side = side;
            Price = price;
            Volume = volume;
            DateTimeMs = dateTimeMs;
            NumberOfTrades = numberOfTrades;
            Unbundled = unbundled;
        }

        public uint Sequence { get; }
        public int Side { get; }
        public double Price { get; }
        public double Volume { get; }
        public long DateTimeMs { get; }
        public uint NumberOfTrades { get; }
        public int Unbundled { get; }
    }

    private struct PriceActionCombineState
    {
        public bool OriginalSummaryActive;
        public TapePrint OriginalSummary;
    }

    private readonly struct DisplayBubblePrint
    {
        public DisplayBubblePrint(uint sequence, int side, double price,
            double volume, long dateTimeMs, int tradeCount, int firstSerial,
            int lastSerial, int columnIndex)
        {
            Sequence = sequence;
            Side = side;
            Price = price;
            Volume = volume;
            DateTimeMs = dateTimeMs;
            TradeCount = tradeCount;
            FirstSerial = firstSerial;
            LastSerial = lastSerial;
            ColumnIndex = columnIndex;
        }

        public uint Sequence { get; }
        public int Side { get; }
        public double Price { get; }
        public double Volume { get; }
        public long DateTimeMs { get; }
        public int TradeCount { get; }
        public int FirstSerial { get; }
        public int LastSerial { get; }
        public int ColumnIndex { get; }
    }

    private readonly struct DisplayZoneSnapshot
    {
        public DisplayZoneSnapshot(int zoneType, int direction, double low,
            double high, double level1382, double level1618, double level2000)
        {
            ZoneType = zoneType;
            Direction = direction;
            Low = low;
            High = high;
            Level1382 = level1382;
            Level1618 = level1618;
            Level2000 = level2000;
        }

        public int ZoneType { get; }
        public int Direction { get; }
        public double Low { get; }
        public double High { get; }
        public double Level1382 { get; }
        public double Level1618 { get; }
        public double Level2000 { get; }
    }

    private struct FiveSecondBar
    {
        public long StartMs;
        public double Open;
        public double High;
        public double Low;
        public double Close;
        public double BuyVolume;
        public double SellVolume;
        public int PrintCount;
    }

    private sealed class MergePreviewSnapshot
    {
        public string Build { get; set; } = "";
        public string Symbol { get; set; } = "";
        public int BarSeconds { get; set; }
        public int StartHHMM { get; set; }
        public int BoundaryIndex { get; set; }
        public string CurrentTime { get; set; } = "";
        public string SourcePath { get; set; } = "";
        public long FileLength { get; set; }
        public DateTime FileLastWriteUtc { get; set; }
        public string HeaderLine { get; set; } = "";
        public string DiagnosticLine { get; set; } = "";
        public string FirstRawLine { get; set; } = "";
        public string LastRawLine { get; set; } = "";
        public string FirstMergedLine { get; set; } = "";
        public string LastMergedLine { get; set; } = "";
        public List<MergePreviewBar> Raw { get; } = new();
        public List<MergePreviewBar> Merged { get; } = new();
    }

    private readonly struct MergePreviewBar
    {
        public MergePreviewBar(int index, long dateTimeMs, double open,
            double high, double low, double close, int firstSource,
            int lastSource, int sourceBars, int pauseBars, int mergeMark,
            double volume = 0.0, double bidVolume = 0.0,
            double askVolume = 0.0, double pocPrice = 0.0,
            double pocVolume = 0.0)
        {
            Index = index;
            DateTimeMs = dateTimeMs;
            Open = open;
            High = high;
            Low = low;
            Close = close;
            FirstSource = firstSource;
            LastSource = lastSource;
            SourceBars = sourceBars;
            PauseBars = pauseBars;
            MergeMark = mergeMark;
            Volume = volume > 0.0 ? volume : Math.Max(1.0, sourceBars);
            BidVolume = bidVolume;
            AskVolume = askVolume;
            PocPrice = pocPrice;
            PocVolume = pocVolume;
        }

        public int Index { get; }
        public long DateTimeMs { get; }
        public double Open { get; }
        public double High { get; }
        public double Low { get; }
        public double Close { get; }
        public int FirstSource { get; }
        public int LastSource { get; }
        public int SourceBars { get; }
        public int PauseBars { get; }
        public int MergeMark { get; }
        public double Volume { get; }
        public double BidVolume { get; }
        public double AskVolume { get; }
        public double PocPrice { get; }
        public double PocVolume { get; }
    }

    private enum TapeReadResult
    {
        Fresh,
        KeepLast,
        Fallback
    }

    private struct RowRenderState
    {
        public string TapeText;
        public string PriceText;
        public string LabelText;
        public string QqqText;
        public string MarketStatsText;
        public string BidText;
        public string AskText;
        public string RecentBidText;
        public string RecentAskText;
        public string DeltaText;
        public string PnlText;
        public string BidOrderText;
        public string AskOrderText;
        public string BidAddText;
        public string AskAddText;
        public bool BidOrderVisible;
        public bool AskOrderVisible;
        public bool BidAddVisible;
        public bool AskAddVisible;
        public double BidAddWidth;
        public double AskAddWidth;
        public Brush DeltaFg;
        public Brush PnlFg;
        public Brush TapeFg;
        public Brush LabelFg;
        public Brush QqqFg;
        public Brush MarketStatsFg;
        public Brush BidQtyFg;
        public Brush AskQtyFg;
        public Brush RecentBidFg;
        public Brush RecentAskFg;
        public Brush PriceFg;
        public FontWeight TapeFw;
        public FontWeight LabelFw;
        public FontWeight QqqFw;
        public FontWeight MarketStatsFw;
        public FontWeight BidQtyFw;
        public FontWeight AskQtyFw;
        public FontWeight PriceFw;
        public double PriceFs;
        public double DeltaFs;
        public double DeltaLineHeight;
        public Brush DeltaCellBg;
        public Brush PnlCellBg;
        public Brush TapeCellBg;
        public Brush LabelCellBg;
        public Brush QqqCellBg;
        public Brush MarketStatsCellBg;
        public Brush TapeBarBg;
        public Brush DeltaBarBg;
        public Brush RecentBidBarBg;
        public Brush RecentAskBarBg;
        public Brush BidCellBg;
        public Brush RecentBidCellBg;
        public Brush RecentAskCellBg;
        public Brush AskCellBg;
        public Brush PriceCellBg;
        public Brush BidCellBorder;
        public Brush AskCellBorder;
        public Thickness DeltaBarMargin;
        public Thickness TapeBarMargin;
        public Thickness RecentBidBarMargin;
        public Thickness RecentAskBarMargin;
        public Thickness BidCellBorderThickness;
        public Thickness AskCellBorderThickness;
        public Brush RowLineBrush;
        public Thickness RowLineThickness;

        public readonly bool Matches(in RowRenderState o)
        {
            return BidOrderVisible == o.BidOrderVisible
                && AskOrderVisible == o.AskOrderVisible
                && BidAddVisible == o.BidAddVisible
                && AskAddVisible == o.AskAddVisible
                && Math.Abs(BidAddWidth - o.BidAddWidth) < 0.001
                && Math.Abs(AskAddWidth - o.AskAddWidth) < 0.001
                && PriceFs == o.PriceFs
                && DeltaFs == o.DeltaFs
                && DeltaLineHeight == o.DeltaLineHeight
                && PriceFw.Equals(o.PriceFw)
                && TapeFw.Equals(o.TapeFw)
                && LabelFw.Equals(o.LabelFw)
                && QqqFw.Equals(o.QqqFw)
                && MarketStatsFw.Equals(o.MarketStatsFw)
                && BidQtyFw.Equals(o.BidQtyFw)
                && AskQtyFw.Equals(o.AskQtyFw)
                && DeltaBarMargin.Equals(o.DeltaBarMargin)
                && TapeBarMargin.Equals(o.TapeBarMargin)
                && RecentBidBarMargin.Equals(o.RecentBidBarMargin)
                && RecentAskBarMargin.Equals(o.RecentAskBarMargin)
                && BidCellBorderThickness.Equals(o.BidCellBorderThickness)
                && AskCellBorderThickness.Equals(o.AskCellBorderThickness)
                && RowLineThickness.Equals(o.RowLineThickness)
                && ReferenceEquals(DeltaFg, o.DeltaFg)
                && ReferenceEquals(PnlFg, o.PnlFg)
                && ReferenceEquals(TapeFg, o.TapeFg)
                && ReferenceEquals(LabelFg, o.LabelFg)
                && ReferenceEquals(QqqFg, o.QqqFg)
                && ReferenceEquals(MarketStatsFg, o.MarketStatsFg)
                && ReferenceEquals(BidQtyFg, o.BidQtyFg)
                && ReferenceEquals(AskQtyFg, o.AskQtyFg)
                && ReferenceEquals(RecentBidFg, o.RecentBidFg)
                && ReferenceEquals(RecentAskFg, o.RecentAskFg)
                && ReferenceEquals(PriceFg, o.PriceFg)
                && ReferenceEquals(DeltaCellBg, o.DeltaCellBg)
                && ReferenceEquals(PnlCellBg, o.PnlCellBg)
                && ReferenceEquals(TapeCellBg, o.TapeCellBg)
                && ReferenceEquals(LabelCellBg, o.LabelCellBg)
                && ReferenceEquals(QqqCellBg, o.QqqCellBg)
                && ReferenceEquals(MarketStatsCellBg, o.MarketStatsCellBg)
                && ReferenceEquals(TapeBarBg, o.TapeBarBg)
                && ReferenceEquals(DeltaBarBg, o.DeltaBarBg)
                && ReferenceEquals(RecentBidBarBg, o.RecentBidBarBg)
                && ReferenceEquals(RecentAskBarBg, o.RecentAskBarBg)
                && ReferenceEquals(BidCellBg, o.BidCellBg)
                && ReferenceEquals(RecentBidCellBg, o.RecentBidCellBg)
                && ReferenceEquals(RecentAskCellBg, o.RecentAskCellBg)
                && ReferenceEquals(AskCellBg, o.AskCellBg)
                && ReferenceEquals(PriceCellBg, o.PriceCellBg)
                && ReferenceEquals(BidCellBorder, o.BidCellBorder)
                && ReferenceEquals(AskCellBorder, o.AskCellBorder)
                && ReferenceEquals(RowLineBrush, o.RowLineBrush)
                && string.Equals(PriceText, o.PriceText,
                    StringComparison.Ordinal)
                && string.Equals(LabelText, o.LabelText,
                    StringComparison.Ordinal)
                && string.Equals(QqqText, o.QqqText,
                    StringComparison.Ordinal)
                && string.Equals(MarketStatsText, o.MarketStatsText,
                    StringComparison.Ordinal)
                && string.Equals(TapeText, o.TapeText,
                    StringComparison.Ordinal)
                && string.Equals(BidText, o.BidText,
                    StringComparison.Ordinal)
                && string.Equals(AskText, o.AskText,
                    StringComparison.Ordinal)
                && string.Equals(RecentBidText, o.RecentBidText,
                    StringComparison.Ordinal)
                && string.Equals(RecentAskText, o.RecentAskText,
                    StringComparison.Ordinal)
                && string.Equals(DeltaText, o.DeltaText,
                    StringComparison.Ordinal)
                && string.Equals(PnlText, o.PnlText,
                    StringComparison.Ordinal)
                && string.Equals(BidOrderText, o.BidOrderText,
                    StringComparison.Ordinal)
                && string.Equals(AskOrderText, o.AskOrderText,
                    StringComparison.Ordinal)
                && string.Equals(BidAddText, o.BidAddText,
                    StringComparison.Ordinal)
                && string.Equals(AskAddText, o.AskAddText,
                    StringComparison.Ordinal);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        Publish(enabled: false);
        PublishBridgeHeartbeat(enabled: false);
        _publishTimer.Stop();
        _accessor?.Dispose();
        _mapping?.Dispose();
        _bridgeAccessor?.Dispose();
        _bridgeMapping?.Dispose();
        _commandAccessor?.Dispose();
        _commandMapping?.Dispose();
        _statusAccessor?.Dispose();
        _statusMapping?.Dispose();
        _workingOrdersAccessor?.Dispose();
        _workingOrdersMapping?.Dispose();
        _bookAccessor?.Dispose();
        _bookMapping?.Dispose();
        _tapeAccessor?.Dispose();
        _tapeMapping?.Dispose();
        _labelsAccessor?.Dispose();
        _labelsMapping?.Dispose();
        _qqqLevelsAccessor?.Dispose();
        _qqqLevelsMapping?.Dispose();
        _marketStatsAccessor?.Dispose();
        _marketStatsMapping?.Dispose();
        _displayBubblesAccessor?.Dispose();
        _displayBubblesMapping?.Dispose();
        PublishScaleLink(enabled: false, symbol: _lastBookSymbol,
            centerPrice: _lastLadderCenter, rangePoints: _rangePoints);
        _scaleLinkAccessor?.Dispose();
        _scaleLinkMapping?.Dispose();
        _followerControlAccessor?.Dispose();
        _followerControlMapping?.Dispose();
        _scalpAvgAccessor?.Dispose();
        _scalpAvgMapping?.Dispose();
        base.OnClosed(e);
    }

    private void SpeakVoiceAlert(string text)
    {
        if (!SoundAlertsEnabled())
            return;

        if (!File.Exists(PiperHelperPath))
        {
            _lastVoiceAlertStatus = "VOICE missing";
            return;
        }

        try
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = PiperHelperPath,
                WorkingDirectory = PiperHelperDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add("--text");
            startInfo.ArgumentList.Add(text);
            Process.Start(startInfo)?.Dispose();
            _lastVoiceAlertStatus = $"VOICE {text}";
        }
        catch
        {
            _lastVoiceAlertStatus = "VOICE failed";
        }
    }

    private bool SoundAlertsEnabled()
        => VoiceAlertToggle.IsChecked == true
           && PiperMuteToggle.IsChecked != true;

    private void RefreshSoundToggleState()
    {
        if (VoiceAlertToggle == null)
            return;

        bool soundOn = VoiceAlertToggle.IsChecked == true;
        bool muted = PiperMuteToggle?.IsChecked == true;
        VoiceAlertToggle.Content = soundOn ? "SOUND ON" : "SOUND OFF";
        VoiceAlertToggle.Background = BrushFor(soundOn ? "#2D7048" : "#44242A");
        VoiceAlertToggle.BorderBrush = BrushFor(soundOn ? "#5AE28E" : "#B05560");

        if (PiperMuteToggle != null)
        {
            PiperMuteToggle.Content = muted ? "MUTED" : "MUTE";
            PiperMuteToggle.Background = BrushFor(muted ? "#6A2228" : "#303844");
            PiperMuteToggle.BorderBrush = BrushFor(muted ? "#FF606A" : "#5A6474");
        }
    }

    private void ApplySimulationSkin()
    {
        if (_lastAppliedSimulationSkin == _sierraGlobalSimulation)
            return;

        _lastAppliedSimulationSkin = _sierraGlobalSimulation;
        if (_sierraGlobalSimulation)
        {
            Background = BrushFor("#BFE7FF");
            ShellFrame.Background = BrushFor("#D7F1FF");
            ShellFrame.BorderBrush = BrushFor("#66BDEB");
            SimModeIndicator.Content = "SIM";
            SimModeIndicator.IsChecked = true;
            SimModeIndicator.Background = BrushFor("#BFE7FF");
            SimModeIndicator.Foreground = BrushFor("#05283D");
            SimModeIndicator.BorderBrush = BrushFor("#3C9FD3");
            SizerPanel.BorderBrush = BrushFor("#66BDEB");
            DepthPanel.BorderBrush = BrushFor("#66BDEB");
        }
        else
        {
            Background = BrushFor("#090B10");
            ShellFrame.Background = BrushFor("#12151C");
            ShellFrame.BorderBrush = BrushFor("#252B36");
            SimModeIndicator.Content = "LIVE";
            SimModeIndicator.IsChecked = false;
            SimModeIndicator.Background = BrushFor("#303844");
            SimModeIndicator.Foreground = Brushes.White;
            SimModeIndicator.BorderBrush = BrushFor("#5A6474");
            SizerPanel.BorderBrush = BrushFor("#303844");
            DepthPanel.BorderBrush = BrushFor("#202835");
        }
    }

    private void VoiceAlertToggle_Checked(object sender, RoutedEventArgs e)
    {
        RefreshSoundToggleState();
        _flowAlertSamples.Clear();
        _lastFlowAlertSampleMs = 0;
        _lastFlowAlertSpeakMs = 0;
        _lastVoiceAlertStatus = "SOUND on";
    }

    private void VoiceAlertToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        RefreshSoundToggleState();
        _flowAlertSamples.Clear();
        _lastFlowAlertSampleMs = 0;
        _lastFlowAlertSpeakMs = 0;
        _lastVoiceAlertStatus = "SOUND off";
    }

    private void PiperMuteToggle_Checked(object sender, RoutedEventArgs e)
    {
        RefreshSoundToggleState();
        _flowAlertSamples.Clear();
        _lastFlowAlertSampleMs = 0;
        _lastFlowAlertSpeakMs = 0;
        _lastVoiceAlertStatus = "PIPER muted";
    }

    private void PiperMuteToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        RefreshSoundToggleState();
        _flowAlertSamples.Clear();
        _lastFlowAlertSampleMs = 0;
        _lastFlowAlertSpeakMs = 0;
        _lastVoiceAlertStatus = SoundAlertsEnabled()
            ? "PIPER unmuted" : "SOUND off";
    }

    private void InitializeLevels()
    {
        int[] defaultSizes =
        {
            1, 2, 3, 4, 5,
            6, 7, 8, 9, 10,
            11, 12, 13, 14, 15,
            16, 17, 18, 19, 20
        };

        for (int i = 0; i < SlotCount; ++i)
        {
            _levels.Add(new SizeLevel
            {
                Size = defaultSizes[i],
                IsSelected = false,
                Times = 1,
                ProfitTargetTicks = 0
            });
        }
    }

    private void RegisterCompactSizeButtons()
    {
        _compactSizeButtons.Clear();
        _compactSizeButtons.Add(CompactSize1Button);
        _compactSizeButtons.Add(CompactSize3Button);
        _compactSizeButtons.Add(CompactSize5Button);
        _compactSizeButtons.Add(CompactSize10Button);
        _compactSizeButtons.Add(CompactSize15Button);
        _compactSizeButtons.Add(CompactSize20Button);
    }

    private void BuildLadder()
    {
        LadderGrid.Children.Clear();
        LadderGrid.RowDefinitions.Clear();
        LadderGrid.ColumnDefinitions.Clear();
        _sizeCells.Clear();
        _sizeTexts.Clear();
        _successionCells.Clear();
        _successionTexts.Clear();
        _targetCells.Clear();
        _targetTexts.Clear();

        int groupCount = _narrowFiveWideMode ? 4 : 2;
        int itemsPerGroup = _narrowFiveWideMode ? 5 : 10;
        int rowsPerGroup = 3;
        int totalRows = groupCount * rowsPerGroup + (groupCount - 1);
        for (int r = 0; r < totalRows; ++r)
            LadderGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(((r + 1) % 4 == 0) ? 8
                    : (r % 4 == 0 ? 31 : 24))
            });
        LadderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        for (int i = 0; i < itemsPerGroup; ++i)
            LadderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (int group = 0; group < groupCount; ++group)
        {
            int baseRow = group * 4;
            AddRowLabel("Size", baseRow);
            AddRowLabel("Succ", baseRow + 1);
            AddRowLabel("Target", baseRow + 2);
        }

        for (int i = 0; i < SlotCount; ++i)
        {
            int index = i;
            int group = i / itemsPerGroup;
            int band = group * 4;
            int rowSlot = i % itemsPerGroup;
            TextBlock sizeText = CenteredText(_levels[i].Size.ToString());
            Border sizeCell = ClickCell(sizeText);
            sizeCell.Height = 31;
            sizeCell.MouseLeftButtonDown += (_, e) =>
            {
                SelectSize(index, true);
                e.Handled = true;
            };
            Grid.SetRow(sizeCell, band);
            Grid.SetColumn(sizeCell, rowSlot + 1);
            LadderGrid.Children.Add(sizeCell);
            _sizeCells.Add(sizeCell);
            _sizeTexts.Add(sizeText);

            TextBlock successionText = CenteredText("1");
            Border successionCell = ClickCell(successionText);
            successionCell.MouseLeftButtonDown += (_, e) =>
            {
                BeginSuccessionHold(index);
                e.Handled = true;
            };
            successionCell.MouseLeftButtonUp += (_, e) =>
            {
                CompleteSuccessionLeftClick(index);
                e.Handled = true;
            };
            successionCell.MouseLeave += (_, _) => CancelSuccessionHold();
            successionCell.MouseRightButtonDown += (_, e) =>
            {
                SetTimes(index, _levels[index].Times - 1);
                IncludeSizeWithoutMovingCursor(index);
                e.Handled = true;
            };
            Grid.SetRow(successionCell, band + 1);
            Grid.SetColumn(successionCell, rowSlot + 1);
            LadderGrid.Children.Add(successionCell);
            _successionCells.Add(successionCell);
            _successionTexts.Add(successionText);

            TextBlock targetText = CenteredText("-");
            Border targetCell = ClickCell(targetText);
            targetCell.MouseLeftButtonDown += (_, e) =>
            {
                BeginTargetHold(index);
                e.Handled = true;
            };
            targetCell.MouseLeftButtonUp += (_, e) =>
            {
                CompleteTargetLeftClick(index);
                e.Handled = true;
            };
            targetCell.MouseLeave += (_, _) => CancelTargetHold();
            targetCell.MouseRightButtonDown += (_, e) =>
            {
                double currentTarget = _levels[index].ProfitTargetTicks;
                if (currentTarget > 5.0)
                    SetTarget(index, currentTarget - 1.0);
                IncludeSizeWithoutMovingCursor(index);
                e.Handled = true;
            };
            Grid.SetRow(targetCell, band + 2);
            Grid.SetColumn(targetCell, rowSlot + 1);
            LadderGrid.Children.Add(targetCell);
            _targetCells.Add(targetCell);
            _targetTexts.Add(targetText);
        }
    }

    private void InitializeDomColumns()
    {
        _domColumns.Clear();
        AddDefaultDomColumns(_domColumns);
        LoadDomColumnLayout();
        if (IsLiteFollowerMode)
        {
            ApplyLiteDomColumnProfile();
            SaveDomColumnLayout();
            return;
        }

        EnsurePnlRightOfAsk();
        EnsureMarketStatsRightOfPnl();
    }

    private static void AddDefaultDomColumns(List<DomColumnLayout> target)
    {
        target.Add(new DomColumnLayout(DomColumnId.Delta, "DELTA", 72, 42,
            true));
        target.Add(new DomColumnLayout(DomColumnId.Labels, "LABELS", 104, 72,
            false));
        target.Add(new DomColumnLayout(DomColumnId.Qqq, "ETF", 54, 38,
            true));
        target.Add(new DomColumnLayout(DomColumnId.Price, "PRICE", 58, 46,
            true));
        target.Add(new DomColumnLayout(DomColumnId.Bid, "BID", 76, 42,
            true));
        target.Add(new DomColumnLayout(DomColumnId.RecentBid, "SB", 48, 34,
            true));
        target.Add(new DomColumnLayout(DomColumnId.RecentAsk, "SA", 48, 34,
            true));
        target.Add(new DomColumnLayout(DomColumnId.Ask, "ASK", 54, 42,
            true));
        target.Add(new DomColumnLayout(DomColumnId.Pnl, "P/L", 56, 42,
            true));
        target.Add(new DomColumnLayout(DomColumnId.MarketStats1m, "1m", 42,
            32, true));
        target.Add(new DomColumnLayout(DomColumnId.MarketStats5m, "5m", 42,
            32, true));
        target.Add(new DomColumnLayout(DomColumnId.MarketStats15m, "15m", 48,
            36, true));
        target.Add(new DomColumnLayout(DomColumnId.MarketStats30m, "30m", 64,
            44, true));
        target.Add(new DomColumnLayout(DomColumnId.MarketStats60m, "60m", 72,
            48, true));
        target.Add(new DomColumnLayout(DomColumnId.Tape, "T&S", 0, 0,
            false));
    }

    private static DomColumnLayout DefaultDomColumn(DomColumnId id)
    {
        List<DomColumnLayout> defaults = new();
        AddDefaultDomColumns(defaults);
        foreach (DomColumnLayout column in defaults)
        {
            if (column.Id == id)
                return column;
        }
        return new DomColumnLayout(id, id.ToString(), 48, 24, true);
    }

    private void ApplyLiteDomColumnProfile()
    {
        DomColumnId[] visibleOrder =
        {
            DomColumnId.Delta,
            DomColumnId.Price,
            DomColumnId.RecentBid,
            DomColumnId.RecentAsk
        };

        foreach (DomColumnLayout column in _domColumns)
            column.Visible = false;

        foreach (DomColumnId id in visibleOrder)
        {
            int index = DomColumnIndex(id);
            if (index >= 0)
                _domColumns[index].Visible = true;
        }

        SetLiteColumnWidth(DomColumnId.Delta, 64);
        SetLiteColumnWidth(DomColumnId.Price, 58);
        SetLiteColumnWidth(DomColumnId.RecentBid, 54);
        SetLiteColumnWidth(DomColumnId.RecentAsk, 54);

        List<DomColumnLayout> ordered = new();
        foreach (DomColumnId id in visibleOrder)
        {
            int index = DomColumnIndex(id);
            if (index >= 0)
                ordered.Add(_domColumns[index]);
        }

        foreach (DomColumnLayout column in _domColumns)
        {
            if (!HasDomColumn(ordered, column.Id))
                ordered.Add(column);
        }

        _domColumns.Clear();
        _domColumns.AddRange(ordered);
    }

    private void SetLiteColumnWidth(DomColumnId id, double width)
    {
        int index = DomColumnIndex(id);
        if (index < 0)
            return;

        _domColumns[index].Width = Math.Max(_domColumns[index].MinWidth,
            width);
    }

    private static bool IsMarketStatsColumn(DomColumnId id)
    {
        foreach (DomColumnId statsId in MarketStatsColumnIds)
        {
            if (id == statsId)
                return true;
        }
        return false;
    }

    private static DomColumnId MarketStatsColumnIdForSeconds(int seconds)
    {
        return seconds switch
        {
            60 => DomColumnId.MarketStats1m,
            300 => DomColumnId.MarketStats5m,
            900 => DomColumnId.MarketStats15m,
            1800 => DomColumnId.MarketStats30m,
            3600 => DomColumnId.MarketStats60m,
            _ => DomColumnId.MarketStats1m
        };
    }

    private static bool HasDomColumn(List<DomColumnLayout> columns,
        DomColumnId id)
    {
        foreach (DomColumnLayout column in columns)
        {
            if (column.Id == id)
                return true;
        }
        return false;
    }

    private bool IsRequiredDomColumn(DomColumnId id)
    {
        if (IsLiteFollowerMode)
        {
            return id is DomColumnId.Delta
                or DomColumnId.Price
                or DomColumnId.RecentBid
                or DomColumnId.RecentAsk;
        }

        return id is DomColumnId.Delta
            or DomColumnId.Pnl
            or DomColumnId.Price
            or DomColumnId.Bid
            or DomColumnId.RecentBid
            or DomColumnId.RecentAsk
            or DomColumnId.Ask;
    }

    private void LoadDomColumnLayout()
    {
        try
        {
            if (!File.Exists(DomColumnLayoutPath))
                return;

            List<DomColumnLayout> loaded = new();
            foreach (string rawLine in File.ReadAllLines(DomColumnLayoutPath))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#",
                        StringComparison.Ordinal))
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 2
                    || !Enum.TryParse(parts[0], out DomColumnId id)
                    || HasDomColumn(loaded, id))
                {
                    continue;
                }

                DomColumnLayout defaultColumn = DefaultDomColumn(id);
                double width = Math.Clamp(ParseDoubleOr(parts[1],
                        defaultColumn.Width),
                    defaultColumn.MinWidth, 260.0);
                bool visible = parts.Length < 3
                    ? defaultColumn.Visible
                    : parts[2].Trim() != "0";
                if (IsRequiredDomColumn(id))
                    visible = true;
                loaded.Add(new DomColumnLayout(id, defaultColumn.Label, width,
                    defaultColumn.MinWidth, visible));
            }

            List<DomColumnLayout> defaults = new();
            AddDefaultDomColumns(defaults);
            for (int i = 0; i < defaults.Count; ++i)
            {
                DomColumnLayout column = defaults[i];
                if (!HasDomColumn(loaded, column.Id))
                    loaded.Insert(Math.Min(i, loaded.Count), column);
            }

            if (loaded.Count > 0)
            {
                _domColumns.Clear();
                _domColumns.AddRange(loaded);
            }
        }
        catch
        {
            _domColumns.Clear();
            AddDefaultDomColumns(_domColumns);
        }
    }

    private void SaveDomColumnLayout()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            List<string> lines = new() { "# CHRIS DOM column layout v1" };
            foreach (DomColumnLayout column in _domColumns)
                lines.Add($"{column.Id},{column.Width:0.##},"
                    + (column.Visible ? "1" : "0"));
            File.WriteAllLines(DomColumnLayoutPath, lines);
        }
        catch
        {
            // Column settings are convenience state; never interrupt DOM paint.
        }
    }

    private void ResetDomColumns()
    {
        _domColumns.Clear();
        AddDefaultDomColumns(_domColumns);
        SaveDomColumnLayout();
        BuildDepthGrid();
        RefreshDepth();
    }

    private int DomColumnIndex(DomColumnId id)
    {
        for (int i = 0; i < _domColumns.Count; ++i)
        {
            if (_domColumns[i].Id == id)
                return i;
        }
        return -1;
    }

    private void EnsurePnlRightOfAsk()
    {
        int pnl = DomColumnIndex(DomColumnId.Pnl);
        int ask = DomColumnIndex(DomColumnId.Ask);
        if (pnl < 0 || ask < 0 || pnl == ask + 1)
            return;

        DomColumnLayout pnlColumn = _domColumns[pnl];
        _domColumns.RemoveAt(pnl);
        ask = DomColumnIndex(DomColumnId.Ask);
        _domColumns.Insert(Math.Min(_domColumns.Count, ask + 1), pnlColumn);
        SaveDomColumnLayout();
    }

    private void EnsureMarketStatsRightOfPnl()
    {
        int pnl = DomColumnIndex(DomColumnId.Pnl);
        if (pnl < 0)
            return;

        bool alreadyOrdered = true;
        int expected = pnl + 1;
        foreach (DomColumnId id in MarketStatsColumnIds)
        {
            if (DomColumnIndex(id) != expected)
            {
                alreadyOrdered = false;
                break;
            }
            ++expected;
        }
        if (alreadyOrdered)
            return;

        List<DomColumnLayout> statsColumns = new();
        foreach (DomColumnId id in MarketStatsColumnIds)
        {
            int index = DomColumnIndex(id);
            if (index >= 0)
                statsColumns.Add(_domColumns[index]);
        }
        if (statsColumns.Count == 0)
            return;

        for (int i = _domColumns.Count - 1; i >= 0; --i)
        {
            if (IsMarketStatsColumn(_domColumns[i].Id))
                _domColumns.RemoveAt(i);
        }

        pnl = DomColumnIndex(DomColumnId.Pnl);
        int insertAt = Math.Min(_domColumns.Count, pnl + 1);
        foreach (DomColumnLayout statsColumn in statsColumns)
            _domColumns.Insert(insertAt++, statsColumn);
        SaveDomColumnLayout();
    }

    private double DomColumnWidth(DomColumnId id)
    {
        int index = DomColumnIndex(id);
        if (index >= 0 && index < _domColumns.Count)
        {
            if (!_domColumns[index].Visible)
                return 0.0;
            return Math.Max(_domColumns[index].MinWidth,
                _domColumns[index].Width);
        }
        return DefaultDomColumn(id).Width;
    }

    private void ToggleDomColumn(DomColumnId id)
    {
        int index = DomColumnIndex(id);
        if (index < 0)
            return;
        if (IsRequiredDomColumn(id))
            return;

        _domColumns[index].Visible = !_domColumns[index].Visible;
        SaveDomColumnLayout();
        BuildDepthGrid();
        if (_rowStateValid.Length > 0)
            Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
        RefreshDepth();
    }

    private void ToggleLabelsColumn()
    {
        ToggleDomColumn(DomColumnId.Labels);
    }

    private void ToggleQqqColumn()
    {
        ToggleDomColumn(DomColumnId.Qqq);
    }

    private void ToggleMarketStatsColumn()
    {
        bool showAll = false;
        foreach (DomColumnId id in MarketStatsColumnIds)
        {
            int index = DomColumnIndex(id);
            if (index >= 0 && !_domColumns[index].Visible)
            {
                showAll = true;
                break;
            }
        }

        foreach (DomColumnId id in MarketStatsColumnIds)
        {
            int index = DomColumnIndex(id);
            if (index >= 0)
                _domColumns[index].Visible = showAll;
        }

        SaveDomColumnLayout();
        BuildDepthGrid();
        if (_rowStateValid.Length > 0)
            Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
        RefreshDepth();
    }

    private void TogglePriceActionPanelMode()
    {
        _priceActionPanelMode =
            _priceActionPanelMode == PriceActionPanelMode.MergedBars
                ? PriceActionPanelMode.TimeSales
                : PriceActionPanelMode.MergedBars;
        PriceActionStatusText.Text =
            _priceActionPanelMode == PriceActionPanelMode.MergedBars
                ? " merged" : " T&S";
        RefreshDepth();
    }

    private void MoveDomColumn(DomColumnId id, int direction)
        => TryMoveDomColumn(id, direction, save: true, rebuild: true);

    private bool TryMoveDomColumn(DomColumnId id, int direction, bool save,
        bool rebuild)
    {
        int index = DomColumnIndex(id);
        if (index < 0 || !_domColumns[index].Visible)
            return false;

        int target = index + direction;
        while (target >= 0 && target < _domColumns.Count
            && !_domColumns[target].Visible)
        {
            target += direction;
        }

        if (target < 0 || target >= _domColumns.Count)
            return false;

        (_domColumns[index], _domColumns[target]) =
            (_domColumns[target], _domColumns[index]);
        if (save)
            SaveDomColumnLayout();
        if (rebuild)
        {
            BuildDepthGrid();
            RefreshDepth();
        }
        return true;
    }

    private bool HasVisibleColumnAfter(int index)
    {
        for (int i = index + 1; i < _domColumns.Count; ++i)
        {
            if (_domColumns[i].Visible)
                return true;
        }
        return false;
    }

    private bool IsLastVisibleColumn(int index)
        => _domColumns[index].Visible && !HasVisibleColumnAfter(index);

    private int VisibleDomColumnCount()
    {
        int count = 0;
        foreach (DomColumnLayout column in _domColumns)
        {
            if (column.Visible)
                ++count;
        }
        return Math.Max(1, count);
    }

    private void SyncDomColumnWidthsFromHeader(bool save)
    {
        int count = Math.Min(_domColumns.Count,
            ColumnHeaderGrid.ColumnDefinitions.Count);
        for (int i = 0; i < count; ++i)
        {
            if (!_domColumns[i].Visible)
                continue;

            double width = ColumnHeaderGrid.ColumnDefinitions[i].ActualWidth;
            if (width <= 0.0)
                width = ColumnHeaderGrid.ColumnDefinitions[i].Width.Value;
            width = Math.Clamp(width, _domColumns[i].MinWidth, 260.0);
            _domColumns[i].Width = width;
            if (i < DepthGrid.ColumnDefinitions.Count)
                DepthGrid.ColumnDefinitions[i].Width = new GridLength(width);
        }

        if (save)
            SaveDomColumnLayout();
    }

    private void ResizeDomColumnFromRightEdge(int index,
        double horizontalChange, bool save)
    {
        if (index < 0 || index >= _domColumns.Count
            || !_domColumns[index].Visible)
        {
            return;
        }

        DomColumnLayout column = _domColumns[index];
        double current = Math.Max(column.MinWidth, column.Width);
        double width = Math.Clamp(current + horizontalChange,
            column.MinWidth, 420.0);
        if (Math.Abs(width - current) < 0.1)
            return;

        column.Width = width;
        if (index < ColumnHeaderGrid.ColumnDefinitions.Count)
            ColumnHeaderGrid.ColumnDefinitions[index].Width =
                new GridLength(width);
        if (index < DepthGrid.ColumnDefinitions.Count)
            DepthGrid.ColumnDefinitions[index].Width = new GridLength(width);

        if (save)
            SaveDomColumnLayout();
    }

    private void ResizeDomColumnToWidth(int index, double requestedWidth,
        bool save)
    {
        if (index < 0 || index >= _domColumns.Count
            || !_domColumns[index].Visible)
        {
            return;
        }

        DomColumnLayout column = _domColumns[index];
        double width = Math.Clamp(requestedWidth, column.MinWidth, 420.0);
        double current = Math.Max(column.MinWidth, column.Width);
        if (Math.Abs(width - current) < 0.1)
        {
            if (save)
            {
                if (_rowStateValid.Length > 0)
                    Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
                SaveDomColumnLayout();
            }
            return;
        }

        column.Width = width;
        if (index < ColumnHeaderGrid.ColumnDefinitions.Count)
            ColumnHeaderGrid.ColumnDefinitions[index].Width =
                new GridLength(width);
        if (index < DepthGrid.ColumnDefinitions.Count)
            DepthGrid.ColumnDefinitions[index].Width = new GridLength(width);

        if (save)
        {
            if (_rowStateValid.Length > 0)
                Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
            SaveDomColumnLayout();
        }
    }

    private void ApplyDomColumnOutsideEdgeResize(bool enabled, int index,
        double requestedWidth, double startColumnWidth,
        double startWindowWidth)
    {
        if (!enabled || WindowState != WindowState.Normal
            || index < 0 || index >= _domColumns.Count
            || !_domColumns[index].Visible)
        {
            return;
        }

        DomColumnLayout column = _domColumns[index];
        double appliedWidth = Math.Clamp(requestedWidth, column.MinWidth,
            420.0);
        double columnDelta = appliedWidth - startColumnWidth;
        if (Math.Abs(columnDelta) < 0.1)
            return;

        double baseWindowWidth = double.IsFinite(startWindowWidth)
            && startWindowWidth > 0.0 ? startWindowWidth : ActualWidth;
        if (baseWindowWidth <= 0.0 || !double.IsFinite(baseWindowWidth))
            return;

        double nextWindowWidth = Math.Max(MinWidth,
            baseWindowWidth + columnDelta);
        if (double.IsFinite(nextWindowWidth)
            && Math.Abs(nextWindowWidth - Width) >= 0.1)
        {
            Width = nextWindowWidth;
        }
    }

    private void BuildDomColumnDefinitions()
    {
        ColumnHeaderGrid.Children.Clear();
        ColumnHeaderGrid.ColumnDefinitions.Clear();
        DepthGrid.ColumnDefinitions.Clear();

        for (int i = 0; i < _domColumns.Count; ++i)
        {
            DomColumnLayout column = _domColumns[i];
            double width = column.Visible
                ? Math.Max(column.MinWidth, column.Width)
                : 0.0;
            ColumnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(width),
                MinWidth = column.Visible ? column.MinWidth : 0.0
            });
            DepthGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(width),
                MinWidth = column.Visible ? column.MinWidth : 0.0
            });

            if (!column.Visible)
                continue;

            Border header = BuildDomColumnHeader(column, i);
            Grid.SetColumn(header, i);
            ColumnHeaderGrid.Children.Add(header);
        }
    }

    private Border BuildDomColumnHeader(DomColumnLayout column, int columnIndex)
    {
        TextBlock text = new()
        {
            Text = column.Label,
            Foreground = BrushFor("#C8D2E0"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        Border header = new()
        {
            Background = BrushFor("#111720"),
            BorderBrush = BrushFor("#263142"),
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = text,
            ContextMenu = BuildDomColumnContextMenu(column.Id),
            ToolTip =
                $"{column.Label}: hold middle to move, right-click to move/reset, drag edge to resize"
        };
        header.PreviewMouseLeftButtonDown += (sender, e) =>
            DomColumnHeader_MouseLeftButtonDown(sender, e, columnIndex);
        header.PreviewMouseMove += (sender, e) =>
            DomColumnHeader_MouseMove(sender, e, columnIndex);
        header.PreviewMouseLeftButtonUp += (_, e) =>
            DomColumnHeader_MouseLeftButtonUp(e);
        header.LostMouseCapture += (_, _) => EndDomColumnResize(save: true);
        header.MouseLeave += (_, _) =>
        {
            if (!_domColumnResizeActive)
                header.Cursor = Cursors.Arrow;
        };
        AttachColumnMoveGesture(header, column.Id);
        return header;
    }

    private static bool IsNearHeaderLeftEdge(FrameworkElement header,
        Point point)
    {
        return point.X <= 8.0;
    }

    private static bool IsNearHeaderRightEdge(FrameworkElement header,
        Point point)
    {
        double width = header.ActualWidth > 0.0 ? header.ActualWidth
            : header.RenderSize.Width;
        return width > 0.0 && point.X >= width - 8.0;
    }

    private void DomColumnHeader_MouseLeftButtonDown(object sender,
        MouseButtonEventArgs e, int columnIndex)
    {
        if (sender is not FrameworkElement header)
            return;

        Point point = e.GetPosition(header);
        bool leftEdge = IsNearHeaderLeftEdge(header, point);
        bool rightEdge = IsNearHeaderRightEdge(header, point);
        if (!leftEdge && !rightEdge)
            return;

        if (columnIndex < 0 || columnIndex >= _domColumns.Count
            || !_domColumns[columnIndex].Visible)
        {
            return;
        }

        _domColumnResizeActive = true;
        _domColumnResizeIndex = columnIndex;
        _domColumnResizeTargetIndex = columnIndex;
        _domColumnResizeFromLeftEdge = leftEdge;
        _domColumnResizeMovesWindowEdge = rightEdge
            && IsMarketStatsColumn(_domColumns[columnIndex].Id)
            && IsLastVisibleColumn(columnIndex);
        _domColumnResizeStartScreenX = PointToScreen(e.GetPosition(this)).X;
        _domColumnResizeStartWidth = Math.Max(_domColumns[columnIndex].MinWidth,
            _domColumns[columnIndex].Width);
        _domColumnResizeStartWindowWidth = Width;
        _domColumnResizePendingWidth = _domColumnResizeStartWidth;
        header.Cursor = Cursors.SizeWE;
        header.CaptureMouse();
        e.Handled = true;
    }

    private void DomColumnHeader_MouseMove(object sender, MouseEventArgs e,
        int columnIndex)
    {
        if (sender is not FrameworkElement header)
            return;

        if (_domColumnResizeActive)
        {
            if (_domColumnResizeTargetIndex < 0
                || _domColumnResizeTargetIndex >= _domColumns.Count)
            {
                return;
            }

            double screenX = PointToScreen(e.GetPosition(this)).X;
            double dx = screenX - _domColumnResizeStartScreenX;
            _domColumnResizePendingWidth = _domColumnResizeStartWidth
                + (_domColumnResizeFromLeftEdge ? -dx : dx);
            if (!_domColumnResizeFramePending)
            {
                _domColumnResizeFramePending = true;
                CompositionTarget.Rendering += OnDomColumnResizeFrame;
            }
            e.Handled = true;
            return;
        }

        Point local = e.GetPosition(header);
        header.Cursor = IsNearHeaderLeftEdge(header, local)
            || IsNearHeaderRightEdge(header, local)
            ? Cursors.SizeWE
            : Cursors.Arrow;
    }

    private void OnDomColumnResizeFrame(object? sender, EventArgs e)
    {
        _domColumnResizeFramePending = false;
        CompositionTarget.Rendering -= OnDomColumnResizeFrame;
        if (!_domColumnResizeActive)
            return;

        ResizeDomColumnToWidth(_domColumnResizeTargetIndex,
            _domColumnResizePendingWidth, save: false);
        ApplyDomColumnOutsideEdgeResize(_domColumnResizeMovesWindowEdge,
            _domColumnResizeTargetIndex, _domColumnResizePendingWidth,
            _domColumnResizeStartWidth, _domColumnResizeStartWindowWidth);
    }

    private void DomColumnHeader_MouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_domColumnResizeActive)
            return;

        EndDomColumnResize(save: true);
        e.Handled = true;
    }

    private void EndDomColumnResize(bool save)
    {
        if (!_domColumnResizeActive)
            return;

        if (_domColumnResizeFramePending)
        {
            _domColumnResizeFramePending = false;
            CompositionTarget.Rendering -= OnDomColumnResizeFrame;
        }

        int targetIndex = _domColumnResizeTargetIndex;
        bool moveWindowEdge = _domColumnResizeMovesWindowEdge;
        double pendingWidth = _domColumnResizePendingWidth;
        double startWidth = _domColumnResizeStartWidth;
        double startWindowWidth = _domColumnResizeStartWindowWidth;
        _domColumnResizeActive = false;
        _domColumnResizeIndex = -1;
        _domColumnResizeTargetIndex = -1;
        _domColumnResizeFromLeftEdge = false;
        _domColumnResizeMovesWindowEdge = false;
        if (Mouse.Captured is FrameworkElement captured)
        {
            captured.Cursor = Cursors.Arrow;
            captured.ReleaseMouseCapture();
        }

        if (save && targetIndex >= 0 && targetIndex < _domColumns.Count)
        {
            ResizeDomColumnToWidth(targetIndex, pendingWidth, save: true);
            ApplyDomColumnOutsideEdgeResize(moveWindowEdge, targetIndex,
                pendingWidth, startWidth, startWindowWidth);
        }
        RefreshDepth();
    }

    private void AttachColumnMoveGesture(FrameworkElement element,
        DomColumnId columnId)
    {
        element.MouseLeftButtonDown += (_, e) =>
            BeginDomColumnMoveHold(columnId, element, e);
    }

    private void BeginDomColumnMoveHold(DomColumnId columnId,
        FrameworkElement element, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left
            || (Keyboard.Modifiers & ModifierKeys.Control) != 0
            || _rangeDragActive || _orderDragActive
            || _orderCancelHoldActive || _domColumnResizeActive)
        {
            return;
        }

        int index = DomColumnIndex(columnId);
        if (index < 0 || !_domColumns[index].Visible)
            return;

        CancelDomColumnMoveHold();
        _domColumnMoveHoldPending = true;
        _domColumnMoveActive = false;
        _domColumnMoveMoved = false;
        _domColumnMoveId = columnId;
        _domColumnMoveStartIndex = index;
        _domColumnMoveCurrentIndex = index;
        _domColumnMoveStartScreenPoint = PointToScreen(e.GetPosition(this));
        _domColumnMoveStartElement = element;
        _domColumnMoveHoldTimer.Start();
    }

    private void DomColumnMoveHoldTimer_Tick(object? sender, EventArgs e)
    {
        _domColumnMoveHoldTimer.Stop();
        if (!_domColumnMoveHoldPending || Mouse.LeftButton != MouseButtonState.Pressed
            || _rangeDragActive || _orderDragActive || _orderCancelHoldActive
            || _domColumnResizeActive || _domColumnMoveStartElement == null
            || !_domColumnMoveStartElement.IsMouseOver)
        {
            CancelDomColumnMoveHold();
            return;
        }

        int index = DomColumnIndex(_domColumnMoveId);
        if (index < 0 || !_domColumns[index].Visible)
        {
            CancelDomColumnMoveHold();
            return;
        }

        _domColumnMoveHoldPending = false;
        _domColumnMoveActive = true;
        _domColumnMoveCurrentIndex = index;
        Cursor = Cursors.SizeAll;
        CaptureMouse();
        ShowDomColumnMoveHighlight();
    }

    private void DomColumnMove_WindowMouseMove(object sender, MouseEventArgs e)
    {
        if (_domColumnMoveHoldPending)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed
                || HasDomColumnMoveExceededHoldSlop(e))
            {
                CancelDomColumnMoveHold();
            }
            return;
        }

        if (!_domColumnMoveActive)
            return;

        MoveActiveDomColumnForPointer(e);
        e.Handled = true;
    }

    private void DomColumnMove_WindowMouseLeftButtonUp(object sender,
        MouseButtonEventArgs e)
    {
        if (_domColumnMoveHoldPending)
        {
            CancelDomColumnMoveHold();
            return;
        }

        if (!_domColumnMoveActive)
            return;

        EndDomColumnMove(save: true);
        e.Handled = true;
    }

    private bool HasDomColumnMoveExceededHoldSlop(MouseEventArgs e)
    {
        Point screenPoint = PointToScreen(e.GetPosition(this));
        return Math.Abs(screenPoint.X - _domColumnMoveStartScreenPoint.X)
            > DomColumnMoveHoldSlopPx
            || Math.Abs(screenPoint.Y - _domColumnMoveStartScreenPoint.Y)
            > DomColumnMoveHoldSlopPx;
    }

    private void MoveActiveDomColumnForPointer(MouseEventArgs e)
    {
        if (!_domColumnMoveActive)
            return;

        double x = e.GetPosition(ColumnHeaderGrid).X;
        for (int guard = 0; guard < _domColumns.Count; ++guard)
        {
            int index = DomColumnIndex(_domColumnMoveId);
            if (index < 0 || !_domColumns[index].Visible
                || !TryGetDomColumnBounds(index, out double left,
                    out double right))
            {
                return;
            }

            int direction = 0;
            if (x > right + DomColumnMoveSwapSlopPx)
                direction = 1;
            else if (x < left - DomColumnMoveSwapSlopPx)
                direction = -1;
            else
                return;

            if (!TryMoveDomColumn(_domColumnMoveId, direction, save: false,
                    rebuild: true))
            {
                return;
            }

            _domColumnMoveMoved = true;
            _domColumnMoveCurrentIndex = DomColumnIndex(_domColumnMoveId);
            ShowDomColumnMoveHighlight();
        }
    }

    private bool TryGetDomColumnBounds(int index, out double left,
        out double right)
    {
        left = 0.0;
        right = 0.0;
        if (index < 0 || index >= ColumnHeaderGrid.ColumnDefinitions.Count)
            return false;

        ColumnHeaderGrid.UpdateLayout();
        for (int i = 0; i < ColumnHeaderGrid.ColumnDefinitions.Count; ++i)
        {
            double width = ColumnHeaderGrid.ColumnDefinitions[i].ActualWidth;
            if (width <= 0.0)
                width = ColumnHeaderGrid.ColumnDefinitions[i].Width.Value;
            double next = left + Math.Max(0.0, width);
            if (i == index)
            {
                right = next;
                return right > left;
            }
            left = next;
        }
        return false;
    }

    private void ShowDomColumnMoveHighlight()
    {
        RemoveDomColumnMoveHighlight();
        int column = DomColumnIndex(_domColumnMoveId);
        if (column < 0)
            return;

        if (column < ColumnHeaderGrid.ColumnDefinitions.Count)
        {
            _domColumnMoveHeaderHighlight = new Border
            {
                Background = BrushFor("#E87800"),
                BorderBrush = BrushFor("#FFC04C"),
                BorderThickness = new Thickness(1),
                Opacity = 0.74,
                IsHitTestVisible = false
            };
            Grid.SetColumn(_domColumnMoveHeaderHighlight, column);
            Panel.SetZIndex(_domColumnMoveHeaderHighlight, 100);
            ColumnHeaderGrid.Children.Add(_domColumnMoveHeaderHighlight);
        }

        if (column < DepthGrid.ColumnDefinitions.Count
            && DepthGrid.RowDefinitions.Count > 0)
        {
            _domColumnMoveBodyHighlight = new Border
            {
                Background = BrushFor("#E87800"),
                BorderBrush = BrushFor("#FFC04C"),
                BorderThickness = new Thickness(1, 0, 1, 0),
                Opacity = 0.34,
                IsHitTestVisible = false
            };
            Grid.SetColumn(_domColumnMoveBodyHighlight, column);
            Grid.SetRow(_domColumnMoveBodyHighlight, 0);
            Grid.SetRowSpan(_domColumnMoveBodyHighlight,
                DepthGrid.RowDefinitions.Count);
            Panel.SetZIndex(_domColumnMoveBodyHighlight, 90);
            DepthGrid.Children.Add(_domColumnMoveBodyHighlight);
        }
    }

    private void RemoveDomColumnMoveHighlight()
    {
        if (_domColumnMoveHeaderHighlight?.Parent is Panel headerParent)
            headerParent.Children.Remove(_domColumnMoveHeaderHighlight);
        if (_domColumnMoveBodyHighlight?.Parent is Panel bodyParent)
            bodyParent.Children.Remove(_domColumnMoveBodyHighlight);

        _domColumnMoveHeaderHighlight = null;
        _domColumnMoveBodyHighlight = null;
    }

    private void CancelDomColumnMoveHold()
    {
        _domColumnMoveHoldTimer.Stop();
        _domColumnMoveHoldPending = false;
        _domColumnMoveStartElement = null;
        _domColumnMoveStartIndex = -1;
        _domColumnMoveCurrentIndex = -1;
    }

    private void EndDomColumnMove(bool save)
    {
        _domColumnMoveHoldTimer.Stop();
        bool moved = _domColumnMoveMoved;
        _domColumnMoveHoldPending = false;
        _domColumnMoveActive = false;
        _domColumnMoveMoved = false;
        _domColumnMoveStartElement = null;
        _domColumnMoveStartIndex = -1;
        _domColumnMoveCurrentIndex = -1;
        RemoveDomColumnMoveHighlight();
        Cursor = Cursors.Arrow;
        if (Mouse.Captured == this)
            ReleaseMouseCapture();

        if (save && moved)
        {
            SaveDomColumnLayout();
            RefreshDepth();
        }
    }

    private ContextMenu BuildDomColumnContextMenu(DomColumnId id)
    {
        ContextMenu menu = new();
        MenuItem moveLeft = new() { Header = "Move left" };
        moveLeft.Click += (_, _) => MoveDomColumn(id, -1);
        MenuItem moveRight = new() { Header = "Move right" };
        moveRight.Click += (_, _) => MoveDomColumn(id, 1);
        MenuItem toggle = new()
        {
            Header = _domColumns[DomColumnIndex(id)].Visible
                ? "Hide column" : "Show column",
            IsEnabled = !IsRequiredDomColumn(id)
        };
        toggle.Click += (_, _) => ToggleDomColumn(id);
        MenuItem reset = new() { Header = "Reset columns" };
        reset.Click += (_, _) => ResetDomColumns();
        menu.Items.Add(moveLeft);
        menu.Items.Add(moveRight);
        menu.Items.Add(toggle);
        menu.Items.Add(new Separator());
        menu.Items.Add(reset);
        return menu;
    }

    private void BuildDepthGrid()
    {
        DepthGrid.Children.Clear();
        DepthGrid.RowDefinitions.Clear();
        DepthGrid.ColumnDefinitions.Clear();
        _ladderDeltaTexts.Clear();
        _ladderDeltaBars.Clear();
        _ladderLabelTexts.Clear();
        _ladderLabelCells.Clear();
        _ladderQqqTexts.Clear();
        _ladderQqqCells.Clear();
        _ladderMarketStatsTexts.Clear();
        _ladderMarketStatsCells.Clear();
        _marketStatsOverlayCanvases.Clear();
        _ladderPnlTexts.Clear();
        _ladderPnlCells.Clear();
        _ladderTapeTexts.Clear();
        _ladderTapeBars.Clear();
        _ladderBidQtyTexts.Clear();
        _ladderPriceTexts.Clear();
        _ladderRecentBidTexts.Clear();
        _ladderRecentAskTexts.Clear();
        _ladderRecentBidBars.Clear();
        _ladderRecentAskBars.Clear();
        _ladderAskQtyTexts.Clear();
        _ladderBidOrderMarkers.Clear();
        _ladderBidOrderTexts.Clear();
        _ladderAskOrderMarkers.Clear();
        _ladderAskOrderTexts.Clear();
        _ladderBidAddMarkers.Clear();
        _ladderBidAddTexts.Clear();
        _ladderAskAddMarkers.Clear();
        _ladderAskAddTexts.Clear();
        _ladderDeltaCells.Clear();
        _ladderTapeCells.Clear();
        _ladderBidCells.Clear();
        _ladderPriceCells.Clear();
        _ladderRecentBidCells.Clear();
        _ladderRecentAskCells.Clear();
        _ladderAskCells.Clear();
        _ladderRowLines.Clear();
        _ladderPrices.Clear();

        if (_ladderRows <= 0)
            _ladderRows = 201;
        BuildDomColumnDefinitions();

        for (int row = 0; row < _ladderRows; ++row)
        {
            DepthGrid.RowDefinitions.Add(new RowDefinition
            {
                Height = new GridLength(_ladderRowHeight)
            });

            Border deltaCell = LadderCell("#151A22");
            Border pnlCell = LadderCell("#050505");
            Border tapeCell = LadderCell("#050505");
            Border labelCell = LadderCell("#050505");
            Border qqqCell = LadderCell("#050505");
            Border priceCell = LadderCell("#050505");
            Border bidCell = LadderCell("#064B83");
            Border recentBidCell = LadderCell("#23070A");
            Border recentAskCell = LadderCell("#06351E");
            Border askCell = LadderCell("#6B1015");
            Border line = new()
            {
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                IsHitTestVisible = false
            };

            Grid deltaGrid = new();
            Border deltaBar = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Opacity = 0.92
            };
            TextBlock delta = LadderText("#DCE5EF", TextAlignment.Right);
            delta.HorizontalAlignment = HorizontalAlignment.Stretch;
            delta.FontWeight = FontWeights.Black;
            delta.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            Panel.SetZIndex(deltaBar, 1);
            Panel.SetZIndex(delta, 2);
            deltaGrid.Children.Add(deltaBar);
            deltaGrid.Children.Add(delta);
            TextBlock pnl = LadderText("#8B94A6", TextAlignment.Right);
            pnl.HorizontalAlignment = HorizontalAlignment.Stretch;
            pnl.FontWeight = FontWeights.Bold;
            TextBlock tape = LadderText("#F6F8FA", TextAlignment.Center);
            TextBlock label = LadderText("#FFD45A", TextAlignment.Center);
            label.HorizontalAlignment = HorizontalAlignment.Stretch;
            label.FontSize = 10.5;
            label.FontWeight = FontWeights.Black;
            TextBlock qqq = LadderText("#77E7FF", TextAlignment.Center);
            qqq.HorizontalAlignment = HorizontalAlignment.Stretch;
            qqq.FontSize = 9;
            qqq.FontWeight = FontWeights.Bold;
            List<(DomColumnId Id, Border Cell, TextBlock Text)> marketStatsCells =
                new();
            foreach (DomColumnId statsId in MarketStatsColumnIds)
            {
                Border statsCell = LadderCell("#050505");
                TextBlock statsText = LadderText("#6F7784",
                    TextAlignment.Center);
                statsText.HorizontalAlignment = HorizontalAlignment.Stretch;
                statsText.FontSize = 10.5;
                statsText.FontWeight = FontWeights.Bold;
                statsCell.Child = statsText;
                marketStatsCells.Add((statsId, statsCell, statsText));
            }
            Grid tapeGrid = new();
            Border tapeBar = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Margin = TapeHiddenBarMargin(DomColumnWidth(DomColumnId.Tape)),
                Opacity = 0.95,
                IsHitTestVisible = false
            };
            tape.HorizontalAlignment = HorizontalAlignment.Stretch;
            tape.FontWeight = FontWeights.Bold;
            tapeGrid.Children.Add(tapeBar);
            tapeGrid.Children.Add(tape);
            TextBlock price = LadderText("#F2F5F8", TextAlignment.Center);
            TextBlock bidQty = LadderText("#A8D8FF", TextAlignment.Right);
            TextBlock recentBid = LadderText("#FFDDE2", TextAlignment.Right);
            TextBlock recentAsk = LadderText("#D8FFF0", TextAlignment.Left);
            TextBlock askQty = LadderText("#FFD6D6", TextAlignment.Left);
            Grid recentBidGrid = new();
            Grid recentAskGrid = new();
            Border recentBidBar = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Margin = RecentHiddenBarMargin(
                    DomColumnWidth(DomColumnId.RecentBid), true),
                Opacity = 0.96,
                IsHitTestVisible = false
            };
            Border recentAskBar = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Margin = RecentHiddenBarMargin(
                    DomColumnWidth(DomColumnId.RecentAsk), false),
                Opacity = 0.96,
                IsHitTestVisible = false
            };
            recentBid.HorizontalAlignment = HorizontalAlignment.Stretch;
            recentAsk.HorizontalAlignment = HorizontalAlignment.Stretch;
            recentBid.FontWeight = FontWeights.Black;
            recentAsk.FontWeight = FontWeights.Black;
            Panel.SetZIndex(recentBidBar, 1);
            Panel.SetZIndex(recentAskBar, 1);
            Panel.SetZIndex(recentBid, 2);
            Panel.SetZIndex(recentAsk, 2);
            recentBidGrid.Children.Add(recentBidBar);
            recentBidGrid.Children.Add(recentBid);
            recentAskGrid.Children.Add(recentAskBar);
            recentAskGrid.Children.Add(recentAsk);
            Border bidOrderMarker = LadderOrderMarker("#00D94A",
                HorizontalAlignment.Left);
            TextBlock bidOrderText = LadderOrderText(Brushes.Black);
            bidOrderMarker.Child = bidOrderText;
            Border askOrderMarker = LadderOrderMarker("#FF3A3A",
                HorizontalAlignment.Right);
            TextBlock askOrderText = LadderOrderText(Brushes.White);
            askOrderMarker.Child = askOrderText;
            Border bidAddMarker = LadderLiquidityAddMarker("#00BFFF",
                HorizontalAlignment.Left);
            TextBlock bidAddText = LadderOrderText(Brushes.Black);
            bidAddMarker.Child = bidAddText;
            Border askAddMarker = LadderLiquidityAddMarker("#960000",
                HorizontalAlignment.Right);
            TextBlock askAddText = LadderOrderText(Brushes.White);
            askAddMarker.Child = askAddText;
            Grid bidGrid = new();
            Grid askGrid = new();
            Panel.SetZIndex(bidAddMarker, 1);
            Panel.SetZIndex(askAddMarker, 1);
            Panel.SetZIndex(bidQty, 2);
            Panel.SetZIndex(askQty, 2);
            Panel.SetZIndex(bidOrderMarker, 3);
            Panel.SetZIndex(askOrderMarker, 3);
            bidGrid.Children.Add(bidAddMarker);
            bidGrid.Children.Add(bidQty);
            bidGrid.Children.Add(bidOrderMarker);
            askGrid.Children.Add(askQty);
            askGrid.Children.Add(askAddMarker);
            askGrid.Children.Add(askOrderMarker);

            deltaCell.Child = deltaGrid;
            pnlCell.Child = pnl;
            tapeCell.Child = tapeGrid;
            labelCell.Child = label;
            qqqCell.Child = qqq;
            priceCell.Child = price;
            bidCell.Child = bidGrid;
            recentBidCell.Child = recentBidGrid;
            recentAskCell.Child = recentAskGrid;
            askCell.Child = askGrid;

            AddLadderCell(deltaCell, row, DomColumnId.Delta);
            AddLadderCell(pnlCell, row, DomColumnId.Pnl);
            foreach ((DomColumnId id, Border cell, _) in marketStatsCells)
                AddLadderCell(cell, row, id);
            AddLadderCell(labelCell, row, DomColumnId.Labels);
            AddLadderCell(qqqCell, row, DomColumnId.Qqq);
            AddLadderCell(priceCell, row, DomColumnId.Price);
            AddLadderCell(bidCell, row, DomColumnId.Bid);
            AddLadderCell(recentBidCell, row, DomColumnId.RecentBid);
            AddLadderCell(recentAskCell, row, DomColumnId.RecentAsk);
            AddLadderCell(askCell, row, DomColumnId.Ask);
            AddLadderCell(tapeCell, row, DomColumnId.Tape);
            AttachHover(deltaCell, row, DomColumnId.Delta);
            AttachHover(pnlCell, row, DomColumnId.Pnl);
            foreach ((DomColumnId id, Border cell, _) in marketStatsCells)
                AttachHover(cell, row, id);
            AttachHover(labelCell, row, DomColumnId.Labels);
            AttachHover(qqqCell, row, DomColumnId.Qqq);
            AttachHover(priceCell, row, DomColumnId.Price);
            AttachPriceLadderRecenter(priceCell);
            AttachHover(bidCell, row, DomColumnId.Bid);
            AttachHover(recentBidCell, row, DomColumnId.RecentBid);
            AttachHover(recentAskCell, row, DomColumnId.RecentAsk);
            AttachHover(askCell, row, DomColumnId.Ask);
            AttachColumnMoveGesture(deltaCell, DomColumnId.Delta);
            AttachColumnMoveGesture(pnlCell, DomColumnId.Pnl);
            foreach ((DomColumnId id, Border cell, _) in marketStatsCells)
                AttachColumnMoveGesture(cell, id);
            AttachColumnMoveGesture(labelCell, DomColumnId.Labels);
            AttachColumnMoveGesture(qqqCell, DomColumnId.Qqq);
            AttachColumnMoveGesture(priceCell, DomColumnId.Price);
            AttachColumnMoveGesture(recentBidCell, DomColumnId.RecentBid);
            AttachColumnMoveGesture(recentAskCell, DomColumnId.RecentAsk);
            AttachColumnMoveGesture(tapeCell, DomColumnId.Tape);
            AttachOrderDrag(bidCell, row, true);
            AttachOrderDrag(askCell, row, false);
            Grid.SetRow(line, row);
            Grid.SetColumn(line, 0);
            Grid.SetColumnSpan(line, _domColumns.Count);
            Panel.SetZIndex(line, 20);
            DepthGrid.Children.Add(line);

            _ladderTapeCells.Add(tapeCell);
            _ladderDeltaCells.Add(deltaCell);
            _ladderLabelCells.Add(labelCell);
            _ladderQqqCells.Add(qqqCell);
            _ladderMarketStatsCells.Add(marketStatsCells[0].Cell);
            _ladderBidCells.Add(bidCell);
            _ladderPriceCells.Add(priceCell);
            _ladderRecentBidCells.Add(recentBidCell);
            _ladderRecentAskCells.Add(recentAskCell);
            _ladderAskCells.Add(askCell);
            _ladderRowLines.Add(line);
            _ladderTapeTexts.Add(tape);
            _ladderTapeBars.Add(tapeBar);
            _ladderDeltaTexts.Add(delta);
            _ladderDeltaBars.Add(deltaBar);
            _ladderLabelTexts.Add(label);
            _ladderQqqTexts.Add(qqq);
            _ladderMarketStatsTexts.Add(marketStatsCells[0].Text);
            _ladderPnlTexts.Add(pnl);
            _ladderPnlCells.Add(pnlCell);
            _ladderBidQtyTexts.Add(bidQty);
            _ladderPriceTexts.Add(price);
            _ladderRecentBidTexts.Add(recentBid);
            _ladderRecentAskTexts.Add(recentAsk);
            _ladderRecentBidBars.Add(recentBidBar);
            _ladderRecentAskBars.Add(recentAskBar);
            _ladderAskQtyTexts.Add(askQty);
            _ladderBidOrderMarkers.Add(bidOrderMarker);
            _ladderBidOrderTexts.Add(bidOrderText);
            _ladderAskOrderMarkers.Add(askOrderMarker);
            _ladderAskOrderTexts.Add(askOrderText);
            _ladderBidAddMarkers.Add(bidAddMarker);
            _ladderBidAddTexts.Add(bidAddText);
            _ladderAskAddMarkers.Add(askAddMarker);
            _ladderAskAddTexts.Add(askAddText);
            _ladderPrices.Add(0.0);
        }

        foreach (DomColumnId statsId in MarketStatsColumnIds)
        {
            int marketStatsColumn = DomColumnIndex(statsId);
            if (marketStatsColumn < 0 || !_domColumns[marketStatsColumn].Visible)
                continue;

            Canvas marketStatsCanvas = new()
            {
                IsHitTestVisible = false,
                ClipToBounds = true,
                Background = Brushes.Transparent
            };
            Grid.SetRow(marketStatsCanvas, 0);
            Grid.SetRowSpan(marketStatsCanvas, _ladderRows);
            Grid.SetColumn(marketStatsCanvas, marketStatsColumn);
            Panel.SetZIndex(marketStatsCanvas, 30);
            DepthGrid.Children.Add(marketStatsCanvas);
            _marketStatsOverlayCanvases[statsId] = marketStatsCanvas;
        }

        _stagedRows = new RowRenderState[_ladderRows];
        _rowStates = new RowRenderState[_ladderRows];
        _rowStateValid = new bool[_ladderRows];
        _paintTapeBuckets = new TapeBucket[_ladderRows];
        _paintBidHighRows = new bool[_ladderRows];
        _paintAskHighRows = new bool[_ladderRows];
        _paintBidClusterRows = new bool[_ladderRows];
        _paintAskClusterRows = new bool[_ladderRows];
    }

    private void ApplyDepthGridRowHeight()
    {
        GridLength height = new(_ladderRowHeight);
        for (int i = 0; i < DepthGrid.RowDefinitions.Count; ++i)
            DepthGrid.RowDefinitions[i].Height = height;
    }

    private void BuildOptionCarousel()
    {
        _headerOptions.Clear();
        _headerOptions.Add(new HeaderOption("CD", "CHRIS DOM",
            "#25A77C", ShowSizerPanel, "CHRIS DOM",
            string.Empty,
            string.Empty));
        _headerOptions.Add(new HeaderOption("TR", "Trades",
            "#B8F4FF", ShowTradeJournalWindow, "Trades",
            "Assets/trades-large.png",
            "Assets/trades-small.png"));
        _headerOptions.Add(new HeaderOption("INS", "Trade Insights",
            "#35D7E8", ShowTradeInsightsWindow, "Insights",
            "Assets/trades-large.png",
            "Assets/trades-small.png"));
        _headerOptions.Add(new HeaderOption("LBL", "Labels Column",
            "#FFD400", ToggleLabelsColumn, "Labels",
            string.Empty,
            string.Empty));
        _headerOptions.Add(new HeaderOption("ETF", "ETF Round Levels",
            "#77E7FF", ToggleQqqColumn, "ETF",
            string.Empty,
            string.Empty));
        _headerOptions.Add(new HeaderOption("MST", "Market Stats",
            "#7FFFD4", ToggleMarketStatsColumn, "Market\nStats",
            string.Empty,
            string.Empty));
        _headerOptions.Add(new HeaderOption("HK", "Hotkeys",
            "#FFAA28", CycleTicksPerRow, "Hotkeys",
            "Assets/hotkeys-large.png",
            "Assets/hotkeys-small.png"));
        _headerOptions.Add(new HeaderOption("PM", "Power Meters",
            "#00A8FF", ToggleMockTape, "PowerMeters",
            "Assets/power-meters-large.png",
            "Assets/power-meters-small.png"));
        _headerOptions.Add(new HeaderOption("AP", "Appearance",
            "#D7A56C", ToggleSizingLayout, "Appearance",
            "Assets/appearance-large.png",
            "Assets/appearance-small.png"));

        _optionButtons.Clear();
        OptionCarouselPanel.Children.Clear();
        for (int i = 0; i < 7; ++i)
        {
            Button button = new()
            {
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Cursor = Cursors.Hand,
                Focusable = false,
                FocusVisualStyle = null,
                Template = TransparentButtonTemplate()
            };
            int visibleSlot = i;
            button.Click += (_, _) => OptionButton_Click(visibleSlot);
            button.PreviewMouseLeftButtonDown +=
                OptionButton_PreviewMouseLeftButtonDown;
            button.Tag = visibleSlot;
            button.PreviewMouseWheel += OptionCarousel_MouseWheel;
            _optionButtons.Add(button);
            OptionCarouselPanel.Children.Add(button);
        }

        RefreshOptionCarousel();
    }

    private void RefreshOptionCarousel()
    {
        if (_headerOptions.Count == 0 || _optionButtons.Count == 0)
            return;

        for (int slot = 0; slot < _optionButtons.Count; ++slot)
        {
            int offset = slot - 3;
            int optionIndex = WrapOptionIndex(_optionIndex + offset);
            HeaderOption option = _headerOptions[optionIndex];
            Button button = _optionButtons[slot];

            bool current = offset == 0;
            button.Content = OptionIcon(option, current);
            button.ToolTip = null;
            button.Width = current ? 72 : 40;
            button.Height = current ? 72 : 40;
            button.Opacity = current ? 1.0
                : (Math.Abs(offset) == 1 ? 0.82
                : (Math.Abs(offset) == 2 ? 0.58 : 0.36));
            button.FontSize = current ? 13 : 10;
            button.Background = Brushes.Transparent;
            button.Foreground = Brushes.White;
            button.BorderBrush = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
        }
    }

    private static ControlTemplate TransparentButtonTemplate()
    {
        FrameworkElementFactory presenter =
            new(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,
            HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,
            VerticalAlignment.Center);
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);

        ControlTemplate template = new(typeof(Button));
        template.VisualTree = presenter;
        return template;
    }

    private int WrapOptionIndex(int index)
    {
        int count = _headerOptions.Count;
        if (count <= 0)
            return 0;
        int wrapped = index % count;
        return wrapped < 0 ? wrapped + count : wrapped;
    }

    private UIElement OptionIcon(HeaderOption option, bool current)
    {
        string imagePath = current ? option.LargeImagePath
            : option.SmallImagePath;
        if (!string.IsNullOrWhiteSpace(imagePath))
        {
            Image image = new()
            {
                Source = new BitmapImage(new Uri(imagePath,
                    UriKind.Relative)),
                Stretch = Stretch.Uniform,
                Width = current ? 70 : 36,
                Height = current ? 70 : 36,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(image,
                BitmapScalingMode.HighQuality);
            return image;
        }

        Grid grid = new()
        {
            Width = current ? 68 : 40,
            Height = current ? 41 : 30
        };

        UIElement icon = BuildOptionVectorIcon(option.Label, current);
        if (icon is FrameworkElement fe)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Center;
            fe.VerticalAlignment = current ? VerticalAlignment.Top
                : VerticalAlignment.Center;
            fe.Margin = current ? new Thickness(0, 2, 0, 0)
                : new Thickness(0);
        }
        grid.Children.Add(icon);

        if (current)
        {
            TextBlock label = new()
            {
                Text = option.ShortName,
                Foreground = Brushes.White,
                FontSize = option.ShortName.Length > 10 ? 8 : 9,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(1, 0, 1, 3),
                TextAlignment = TextAlignment.Center
            };
            grid.Children.Add(label);
        }

        return grid;
    }

    private UIElement BuildOptionVectorIcon(string label, bool current)
    {
        double scale = current ? 1.0 : 0.78;
        Canvas canvas = new()
        {
            Width = 28 * scale,
            Height = 22 * scale,
            RenderTransform = new ScaleTransform(scale, scale),
            RenderTransformOrigin = new Point(0.5, 0.5)
        };

        SolidColorBrush white = Brushes.White;
        SolidColorBrush ink = BrushFor("#0B0E14");
        SolidColorBrush accent = label switch
        {
            "CD" => BrushFor("#B8F4FF"),
            "HK" => BrushFor("#FFCC58"),
            "PM" => BrushFor("#5CD8FF"),
            "AP" => BrushFor("#FFD08A"),
            "TR" => BrushFor("#B8F4FF"),
            "LBL" => BrushFor("#FFD400"),
            "ETF" => BrushFor("#77E7FF"),
            "POS" => BrushFor("#B8F4FF"),
            "CL" => BrushFor("#FFFFFF"),
            "DF" => BrushFor("#111111"),
            _ => Brushes.White
        };

        switch (label)
        {
            case "CD":
                AddLine(canvas, 5, 10, 22, 10, white, 3);
                AddRect(canvas, 2, 6, 3, 8, 1, white);
                AddRect(canvas, 6, 3, 4, 14, 1.5, white);
                AddRect(canvas, 18, 3, 4, 14, 1.5, white);
                AddRect(canvas, 23, 6, 3, 8, 1, white);
                AddEllipse(canvas, 17.5, 11.5, 9, 9, BrushFor("#35AFFF"),
                    null, 0);
                AddLine(canvas, 22, 14, 22, 19, white, 1.8);
                AddLine(canvas, 19.5, 16.5, 24.5, 16.5, white, 1.8);
                break;

            case "HK":
                AddRect(canvas, 3, 5, 22, 13, 2, accent);
                for (int r = 0; r < 2; ++r)
                {
                    for (int c = 0; c < 4; ++c)
                        AddRect(canvas, 6 + c * 4.2, 8 + r * 4,
                            2.8, 2.1, 0.7, ink);
                }
                AddPath(canvas, "M17,0 L11,11 L16,11 L13,22 L22,8 L17,8 Z",
                    BrushFor("#FFE17A"));
                break;

            case "PM":
                for (int i = 0; i < 5; ++i)
                {
                    double h = 5 + i * 2.5;
                    AddRect(canvas, 4 + i * 4, 18 - h, 2.6, h, 1,
                        i % 2 == 0 ? accent : Brushes.White);
                }
                AddLine(canvas, 22, 4, 22, 13, accent, 2);
                AddLine(canvas, 19, 4, 25, 4, accent, 2);
                AddLine(canvas, 20, 1, 20, 4, accent, 1.7);
                AddLine(canvas, 24, 1, 24, 4, accent, 1.7);
                break;

            case "AP":
                AddEllipse(canvas, 2.5, 3.5, 11, 11, BrushFor("#FF7A22"),
                    null, 0);
                AddEllipse(canvas, 6.2, 7.2, 3.6, 3.6, ink, null, 0);
                AddEllipse(canvas, 18, 1.5, 8, 8, BrushFor("#4DA3FF"),
                    null, 0);
                AddEllipse(canvas, 20.5, 4, 3, 3, ink, null, 0);
                AddEllipse(canvas, 18.5, 14, 7, 7, white, null, 0);
                AddEllipse(canvas, 20.8, 16.3, 2.4, 2.4, ink, null, 0);
                AddLine(canvas, 8, 20, 21, 7, white, 4);
                AddLine(canvas, 7, 21, 12, 16, BrushFor("#FFB15E"), 4);
                break;

            case "CL":
                AddLine(canvas, 8, 6, 20, 18, white, 3);
                AddLine(canvas, 20, 6, 8, 18, white, 3);
                AddPath(canvas, "M7,4 L24,4 L24,20 L7,20 L2,12 Z",
                    Brushes.Transparent, white, 2);
                break;

            case "DF":
                AddPath(canvas, "M5,2 L19,2 L24,7 L24,20 L5,20 Z",
                    Brushes.White);
                AddRect(canvas, 8, 4, 10, 5, 0.5, ink);
                AddRect(canvas, 9, 13, 11, 7, 1, ink);
                AddRect(canvas, 15, 5, 2, 3, 0.4, Brushes.White);
                break;

            default:
                TextBlock text = new()
                {
                    Text = label,
                    Foreground = accent,
                    FontSize = current ? 16 : 13,
                    FontWeight = FontWeights.Black,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                };
                canvas.Children.Add(text);
                Canvas.SetLeft(text, 3);
                Canvas.SetTop(text, 2);
                break;
        }

        return canvas;
    }

    private static void AddRect(Canvas canvas, double x, double y,
        double width, double height, double radius, Brush fill)
    {
        Rectangle r = new()
        {
            Width = width,
            Height = height,
            RadiusX = radius,
            RadiusY = radius,
            Fill = fill
        };
        Canvas.SetLeft(r, x);
        Canvas.SetTop(r, y);
        canvas.Children.Add(r);
    }

    private static void AddEllipse(Canvas canvas, double x, double y,
        double width, double height, Brush fill, Brush? stroke,
        double strokeThickness)
    {
        Ellipse e = new()
        {
            Width = width,
            Height = height,
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = strokeThickness
        };
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        canvas.Children.Add(e);
    }

    private static void AddLine(Canvas canvas, double x1, double y1,
        double x2, double y2, Brush stroke, double thickness)
    {
        Line line = new()
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        canvas.Children.Add(line);
    }

    private static void AddPath(Canvas canvas, string data, Brush fill)
    {
        AddPath(canvas, data, fill, null, 0);
    }

    private static void AddPath(Canvas canvas, string data, Brush fill,
        Brush? stroke, double strokeThickness)
    {
        System.Windows.Shapes.Path path = new()
        {
            Data = Geometry.Parse(data),
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = strokeThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        canvas.Children.Add(path);
    }

    private void OptionButton_Click(int visibleSlot)
    {
        ActivateHeaderOptionAtSlot(visibleSlot);
    }

    private void OptionButton_PreviewMouseLeftButtonDown(object sender,
        MouseButtonEventArgs e)
    {
        if (sender is not Button button)
            return;
        int visibleSlot = ParseIntOr(button.Tag?.ToString() ?? "", -1);
        if (visibleSlot < 0)
            return;

        int clickedIndex = WrapOptionIndex(_optionIndex + visibleSlot - 3);
        long nowMs = Environment.TickCount64;
        if (clickedIndex == _lastHeaderOptionClickIndex
            && nowMs - _lastHeaderOptionClickMs < 300)
        {
            e.Handled = true;
            return;
        }

        _lastHeaderOptionClickIndex = clickedIndex;
        _lastHeaderOptionClickMs = nowMs;
        ActivateHeaderOptionAtSlot(visibleSlot);
        e.Handled = true;
    }

    private void ActivateHeaderOptionAtSlot(int visibleSlot)
    {
        int offset = visibleSlot - 3;
        int clickedIndex = WrapOptionIndex(_optionIndex + offset);
        _optionIndex = clickedIndex;
        _headerOptions[clickedIndex].Action();
        RefreshOptionCarousel();
    }

    private void OptionCarousel_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _optionIndex = WrapOptionIndex(_optionIndex + (e.Delta < 0 ? 1 : -1));
        RefreshOptionCarousel();
        e.Handled = true;
    }

    private static TextBlock LadderText(string color,
        TextAlignment alignment)
    {
        return new TextBlock
        {
            Text = "",
            Foreground = BrushFor(color),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ClipToBounds = true,
            Margin = new Thickness(3, 0, 3, 0)
        };
    }

    private static Border LadderCell(string color)
    {
        return new Border
        {
            Background = BrushFor(color),
            BorderBrush = DomBrushCache.Get(Color.FromRgb(0, 60, 66)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            ClipToBounds = true
        };
    }

    private static Border LadderOrderMarker(string color,
        HorizontalAlignment alignment)
    {
        return new Border
        {
            Width = 21,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = BrushFor(color),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
    }

    private static Border LadderLiquidityAddMarker(string color,
        HorizontalAlignment alignment)
    {
        return new Border
        {
            Width = 0,
            MinWidth = 0,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = BrushFor(color),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
    }

    private static TextBlock LadderOrderText(Brush foreground)
    {
        return new TextBlock
        {
            Foreground = foreground,
            FontSize = 11,
            FontWeight = FontWeights.Black,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
    }

    private void AddLadderCell(Border cell, int row, DomColumnId columnId)
    {
        Grid.SetRow(cell, row);
        int column = DomColumnIndex(columnId);
        Grid.SetColumn(cell, column >= 0 ? column : 0);
        DepthGrid.Children.Add(cell);
    }

    private void AttachHover(Border cell, int row, DomColumnId columnId)
    {
        cell.MouseEnter += (_, _) => SetHoverRow(row, columnId);
    }

    private void AttachPriceLadderRecenter(Border cell)
    {
        cell.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
                return;

            RecenterDepthLadder();
            e.Handled = true;
        };
    }

    private static int HoverLookDirection(DomColumnId columnId)
    {
        return columnId switch
        {
            DomColumnId.Bid or DomColumnId.RecentBid => -1,
            DomColumnId.Ask or DomColumnId.RecentAsk => 1,
            _ => 0
        };
    }

    private void AttachOrderDrag(Border cell, int row, bool isBuySide)
    {
        if (IsLiteFollowerMode)
            return;

        cell.PreviewMouseLeftButtonDown += (_, e) =>
        {
            long orderId = FindOrderAtRow(row, isBuySide);
            if (orderId == 0)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                    return;

                double price = PriceAtRow(row);
                if (price > 0.0)
                {
                    SendLimitOrderAtPrice(isBuySide, price);
                    e.Handled = true;
                }
                return;
            }

            if (!RequireOrderBridgeArmed("DRAG"))
            {
                e.Handled = true;
                return;
            }

            _orderDragActive = true;
            _dragOrderId = orderId;
            _dragOrderIsBuy = isBuySide;
            _dragOriginalPrice = _workingOrders.TryGetValue(orderId,
                out WorkingOrderMarker? marker) ? marker.Price : 0.0;
            _dragLastSentPrice = _dragOriginalPrice;
            _dragLastSentTimestamp = 0;
            _lastOrderBridgeStatus = isBuySide
                ? $"drag BUY #{orderId}" : $"drag SELL #{orderId}";
            BeginOrderCancelHold(orderId, e.GetPosition(DepthGrid));
            DepthGrid.CaptureMouse();
            e.Handled = true;
        };

        cell.PreviewMouseRightButtonDown += (_, e) =>
        {
            long orderId = FindOrderAtRow(row, isBuySide);
            if (orderId == 0)
                return;

            BeginOrderCancelHold(orderId, e.GetPosition(DepthGrid));
            _lastOrderBridgeStatus = $"hold right cancel #{orderId}";
            DepthGrid.CaptureMouse();
            e.Handled = true;
        };
    }

    private void DepthGrid_OrderRightClickCancel(object sender,
        MouseButtonEventArgs e)
    {
        Point point = e.GetPosition(DepthGrid);
        int row = RowFromDepthPoint(point);
        if (row < 0)
            return;

        DomColumnId? column = ColumnFromDepthPoint(point);
        if (column == DomColumnId.Price)
        {
            ShowScaleRangeDialog();
            e.Handled = true;
            return;
        }

        bool isBuySide;
        if (column == DomColumnId.Bid)
            isBuySide = true;
        else if (column == DomColumnId.Ask)
            isBuySide = false;
        else
            return;

        long orderId = FindOrderAtRow(row, isBuySide);
        if (orderId == 0)
            return;

        BeginOrderCancelHold(orderId, point);
        _lastOrderBridgeStatus = $"hold right cancel #{orderId}";
        DepthGrid.CaptureMouse();
        e.Handled = true;
    }

    private void DepthGrid_OrderRightClickRelease(object sender,
        MouseButtonEventArgs e)
    {
        if (!_orderCancelHoldActive || _orderDragActive)
            return;

        CancelOrderCancelHold();
        _lastOrderBridgeStatus = "cancel hold released";
        if (DepthGrid.IsMouseCaptured)
            DepthGrid.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void BeginOrderCancelHold(long orderId, Point startPoint)
    {
        _orderCancelHoldTimer.Stop();
        _orderCancelHoldActive = true;
        _orderCancelHoldOrderId = orderId;
        _orderCancelHoldStartPoint = startPoint;
        _orderCancelHoldTimer.Start();
    }

    private void CancelOrderCancelHold()
    {
        _orderCancelHoldTimer.Stop();
        _orderCancelHoldActive = false;
        _orderCancelHoldOrderId = 0;
    }

    private void OrderCancelHoldTimer_Tick(object? sender, EventArgs e)
    {
        _orderCancelHoldTimer.Stop();
        if (!_orderCancelHoldActive || _orderCancelHoldOrderId <= 0)
            return;

        long orderId = _orderCancelHoldOrderId;
        _orderCancelHoldActive = false;
        _orderCancelHoldOrderId = 0;
        _orderDragActive = false;
        _dragOrderId = 0;
        if (DepthGrid.IsMouseCaptured)
            DepthGrid.ReleaseMouseCapture();
        SendCancelOrderCommand(orderId);
    }

    private int RowFromDepthPoint(Point point)
    {
        if (_ladderRows <= 0 || _ladderPrices.Count == 0)
            return -1;

        double rowHeight = _ladderRowHeight > 0.0
            ? _ladderRowHeight : DefaultLadderRowHeight;
        int row = (int)Math.Floor(point.Y / rowHeight);
        int maxRow = Math.Min(_ladderRows, _ladderPrices.Count) - 1;
        return row < 0 || row > maxRow ? -1 : row;
    }

    private DomColumnId? ColumnFromDepthPoint(Point point)
    {
        double x = point.X;
        double left = 0.0;
        for (int i = 0; i < DepthGrid.ColumnDefinitions.Count; ++i)
        {
            double right = left + DepthGrid.ColumnDefinitions[i].ActualWidth;
            if (x >= left && x < right)
                return i >= 0 && i < _domColumns.Count
                    ? _domColumns[i].Id : null;
            left = right;
        }
        return null;
    }

    private long FindOrderAtRow(int row, bool isBuySide)
    {
        if (row < 0 || row >= _ladderPrices.Count)
            return 0;

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        long rowTick = PriceToTick(_ladderPrices[row], tickSize);
        int rowTicks = Math.Max(1, _activeLadderRowTicks);
        foreach (WorkingOrderMarker marker in _workingOrders.Values)
        {
            if (marker.IsBuy != isBuySide)
                continue;
            long markerTick = PriceToTick(marker.Price, tickSize);
            if (FloorToBucket(markerTick, rowTicks) == rowTick)
                return marker.OrderId;
        }
        return 0;
    }

    private void SetHoverRow(int row, DomColumnId columnId)
    {
        if (row < 0 || row >= _ladderPrices.Count)
            return;
        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        _hoverPriceTick = PriceToTick(_ladderPrices[row], tickSize);
        _hoverColumnId = columnId;
        int lookDirection = HoverLookDirection(columnId);
        _hoverLookDirection = lookDirection >= 0 ? 1 : -1;
        RefreshDepth();
    }

    private void RebuildLayoutForMode()
    {
        BuildLadder();
        RefreshUi();
        ApplyWindowSizeForMode();
    }

    private void ApplyWindowSizeForMode()
    {
        if (IsLiteFollowerMode)
        {
            UpdateSizerPanelVisibility();
            MinWidth = 620;
            MinHeight = 500;
            if (Width < 660)
                Width = 660;
            Height = Math.Max(Height, 620);
            return;
        }

        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();

        MinWidth = CompactWindowMinWidth;
        MinHeight = 500;
        Width = CompactWindowMinWidth;
        Height = 620;
    }

    private void UpdateSizerPanelVisibility()
    {
        if (IsLiteFollowerMode)
        {
            SizerColumn.Width = new GridLength(0);
            SizerGapColumn.Width = new GridLength(0);
            SizerPanel.Visibility = Visibility.Collapsed;
            SizerRestoreButton.Visibility = Visibility.Collapsed;
            SizerRestoreTabButton.Visibility = Visibility.Collapsed;
            CompactSizerPanel.Visibility = Visibility.Collapsed;
            ExpandedSizerPanel.Visibility = Visibility.Collapsed;
            return;
        }

        if (!_sizerPanelVisible)
        {
            double shrinkBy = Math.Max(0.0, SizerColumn.ActualWidth)
                + SizerGapColumn.ActualWidth;
            MinWidth = CollapsedWindowMinWidth;
            if (shrinkBy > 1.0)
                Width = Math.Max(CollapsedWindowMinWidth, Width - shrinkBy);
            SizerColumn.Width = new GridLength(0);
            SizerGapColumn.Width = new GridLength(0);
            SizerPanel.Visibility = Visibility.Collapsed;
            SizerRestoreButton.Visibility = Visibility.Visible;
            SizerRestoreTabButton.Visibility = Visibility.Collapsed;
            CompactSizerPanel.Visibility = Visibility.Collapsed;
            ExpandedSizerPanel.Visibility = Visibility.Collapsed;
            return;
        }

        MinWidth = _sizerOptionsExpanded
            ? ExpandedWindowMinWidth
            : CompactWindowMinWidth;
        if (_sizerOptionsExpanded && Width < ExpandedWindowMinWidth)
            Width = ExpandedWindowMinWidth;

        SizerColumn.Width = _sizerPanelVisible
            ? new GridLength(_sizerOptionsExpanded
                ? SizerPanelWidth
                : CompactSizerPanelWidth)
            : new GridLength(0);
        SizerGapColumn.Width = new GridLength(8);
        SizerPanel.Visibility = Visibility.Visible;
        SizerRestoreButton.Visibility = Visibility.Collapsed;
        SizerRestoreTabButton.Visibility = Visibility.Collapsed;
        CompactSizerPanel.Visibility = _sizerOptionsExpanded
            ? Visibility.Collapsed : Visibility.Visible;
        ExpandedSizerPanel.Visibility = _sizerOptionsExpanded
            ? Visibility.Visible : Visibility.Collapsed;
        RefreshCompactSizeButtons();
    }

    private void AddRowLabel(string text, int row)
    {
        TextBlock label = new()
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.FromRgb(173, 184, 202)),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 10, 0),
            FontSize = 10
        };
        Grid.SetRow(label, row);
        Grid.SetColumn(label, 0);
        LadderGrid.Children.Add(label);
    }

    private static TextBlock CenteredText(string text)
    {
        return new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold
        };
    }

    private static Border ClickCell(UIElement child)
    {
        return new Border
        {
            Child = child,
            Margin = new Thickness(1.5),
            CornerRadius = new CornerRadius(5),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand
        };
    }

    private void OpenSharedMemory()
    {
        if (IsLiteFollowerMode)
        {
            OpenFollowerControlMemoryIfNeeded(readWrite: false);
            return;
        }

        try
        {
            _mapping = MemoryMappedFile.CreateOrOpen(MappingName, MappingSize,
                MemoryMappedFileAccess.ReadWrite);
            _accessor = _mapping.CreateViewAccessor(0, MappingSize,
                MemoryMappedFileAccess.ReadWrite);
        }
        catch (Exception ex)
        {
            Title = $"CHRIS DOM - shared memory error: {ex.Message}";
        }

        try
        {
            _bridgeMapping = MemoryMappedFile.CreateOrOpen(BridgeMappingName,
                BridgeMappingSize, MemoryMappedFileAccess.ReadWrite);
            _bridgeAccessor = _bridgeMapping.CreateViewAccessor(0,
                BridgeMappingSize, MemoryMappedFileAccess.ReadWrite);
        }
        catch
        {
            _bridgeAccessor?.Dispose();
            _bridgeMapping?.Dispose();
            _bridgeAccessor = null;
            _bridgeMapping = null;
        }

        try
        {
            _commandMapping = MemoryMappedFile.CreateOrOpen(CommandMappingName,
                RingMappingSize, MemoryMappedFileAccess.ReadWrite);
            _commandAccessor = _commandMapping.CreateViewAccessor(0,
                RingMappingSize, MemoryMappedFileAccess.ReadWrite);
            _statusMapping = MemoryMappedFile.CreateOrOpen(StatusMappingName,
                RingMappingSize, MemoryMappedFileAccess.ReadWrite);
            _statusAccessor = _statusMapping.CreateViewAccessor(0,
                RingMappingSize, MemoryMappedFileAccess.ReadWrite);
        }
        catch
        {
            _commandAccessor?.Dispose();
            _commandMapping?.Dispose();
            _statusAccessor?.Dispose();
            _statusMapping?.Dispose();
            _commandAccessor = null;
            _commandMapping = null;
            _statusAccessor = null;
            _statusMapping = null;
        }

        try
        {
            _scaleLinkMapping = MemoryMappedFile.CreateOrOpen(
                ScaleLinkMappingName, ScaleLinkMappingSize,
                MemoryMappedFileAccess.ReadWrite);
            _scaleLinkAccessor = _scaleLinkMapping.CreateViewAccessor(0,
                ScaleLinkMappingSize, MemoryMappedFileAccess.ReadWrite);
            _scaleLinkAccessor.Write(0, ScaleLinkLayoutVersion);
            _scaleLinkAccessor.Write(8, Process.GetCurrentProcess().Id);
        }
        catch
        {
            _scaleLinkAccessor?.Dispose();
            _scaleLinkMapping?.Dispose();
            _scaleLinkAccessor = null;
            _scaleLinkMapping = null;
        }

        OpenWorkingOrdersMemoryIfNeeded();
        OpenFollowerControlMemoryIfNeeded(readWrite: true);
    }

    private void OpenFollowerControlMemoryIfNeeded(bool readWrite)
    {
        if (_followerControlAccessor != null)
            return;

        try
        {
            if (readWrite)
            {
                _followerControlMapping = MemoryMappedFile.CreateOrOpen(
                    FollowerControlMappingName, FollowerControlMappingSize,
                    MemoryMappedFileAccess.ReadWrite);
                _followerControlAccessor =
                    _followerControlMapping.CreateViewAccessor(0,
                        FollowerControlMappingSize,
                        MemoryMappedFileAccess.ReadWrite);
                _followerControlAccessor.Write(0,
                    FollowerControlLayoutVersion);
                _followerControlAccessor.Write(8,
                    Process.GetCurrentProcess().Id);
            }
            else
            {
                _followerControlMapping = MemoryMappedFile.OpenExisting(
                    FollowerControlMappingName, MemoryMappedFileRights.Read);
                _followerControlAccessor =
                    _followerControlMapping.CreateViewAccessor(0,
                        FollowerControlMappingSize,
                        MemoryMappedFileAccess.Read);
            }
        }
        catch
        {
            _followerControlAccessor?.Dispose();
            _followerControlMapping?.Dispose();
            _followerControlAccessor = null;
            _followerControlMapping = null;
        }
    }

    private void PublishScaleLink(bool enabled, string symbol,
        double centerPrice, double rangePoints)
    {
        double halfRange = Math.Max(0.0, rangePoints) * 0.5;
        PublishScaleLinkTopBottom(enabled, symbol, centerPrice, rangePoints,
            centerPrice + halfRange, centerPrice - halfRange);
    }

    private void PublishScaleLinkTopBottom(bool enabled, string symbol,
        double centerPrice, double rangePoints, double topPrice,
        double bottomPrice)
    {
        if (_scaleLinkAccessor == null)
            return;

        if (!double.IsFinite(centerPrice) || centerPrice <= 0.0
            || !double.IsFinite(rangePoints) || rangePoints <= 0.0
            || !double.IsFinite(topPrice) || !double.IsFinite(bottomPrice)
            || topPrice <= bottomPrice)
        {
            enabled = false;
        }

        ulong update = ++_scaleLinkUpdateCounter;
        uint currentSequence = _scaleLinkAccessor.ReadUInt32(4);
        uint oddSequence = (currentSequence % 2u == 0u)
            ? currentSequence + 1u : currentSequence;
        uint evenSequence = oddSequence + 1u;

        _scaleLinkAccessor.Write(4, oddSequence);
        _scaleLinkAccessor.Write(0, ScaleLinkLayoutVersion);
        _scaleLinkAccessor.Write(8, Process.GetCurrentProcess().Id);
        _scaleLinkAccessor.Write(12, 0);
        _scaleLinkAccessor.Write(16, 1); // explicit top/bottom
        _scaleLinkAccessor.Write(20, enabled ? 1 : 0);
        _scaleLinkAccessor.Write(24, rangePoints);
        _scaleLinkAccessor.Write(32, centerPrice);
        _scaleLinkAccessor.Write(40, topPrice);
        _scaleLinkAccessor.Write(48, bottomPrice);
        _scaleLinkAccessor.Write(56, 0.0);
        _scaleLinkAccessor.Write(64, update);
        _scaleLinkAccessor.Write(72,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L);

        byte[] symbolBytes = new byte[64];
        if (!string.IsNullOrWhiteSpace(symbol))
        {
            byte[] raw = Encoding.ASCII.GetBytes(symbol);
            Buffer.BlockCopy(raw, 0, symbolBytes, 0,
                Math.Min(raw.Length, symbolBytes.Length - 1));
        }
        _scaleLinkAccessor.WriteArray(80, symbolBytes, 0,
            symbolBytes.Length);

        double domTopScreenY = -1.0;
        double domBottomScreenY = -1.0;
        if (DepthScroll != null)
        {
            double viewportHeight = DepthScroll.ViewportHeight > 0.0
                ? DepthScroll.ViewportHeight : DepthScroll.ActualHeight;
            if (viewportHeight > 0.0)
            {
                Point screenTop = DepthScroll.PointToScreen(new Point(0.0, 0.0));
                Point screenBottom = DepthScroll.PointToScreen(
                    new Point(0.0, viewportHeight));
                domTopScreenY = screenTop.Y;
                domBottomScreenY = screenBottom.Y;
            }
        }

        _scaleLinkAccessor.Write(144, domTopScreenY);
        _scaleLinkAccessor.Write(152, domBottomScreenY);
        _scaleLinkAccessor.Write(4, evenSequence);

        PublishFollowerControlSnapshot(enabled, symbol, centerPrice,
            rangePoints, topPrice, bottomPrice);
    }

    private void PublishFollowerControlSnapshot(bool enabled, string symbol,
        double centerPrice, double rangePoints, double topPrice,
        double bottomPrice, double? leaderPriceOverride = null)
    {
        if (IsLiteFollowerMode)
            return;

        if (_leaderFollowerCenterSnapshotActive
            && !leaderPriceOverride.HasValue
            && _leaderFollowerCenterSnapshotPrice > 0.0
            && double.IsFinite(_leaderFollowerCenterSnapshotPrice))
        {
            centerPrice = _leaderFollowerCenterSnapshotPrice;
            rangePoints = Math.Clamp(_rangePoints, MinDomRangePoints,
                MaxDomRangePoints);
            double halfRange = rangePoints * 0.5;
            topPrice = centerPrice + halfRange;
            bottomPrice = centerPrice - halfRange;
            leaderPriceOverride = centerPrice;
        }

        OpenFollowerControlMemoryIfNeeded(readWrite: true);
        if (_followerControlAccessor == null)
            return;

        double leaderPrice = leaderPriceOverride ?? LiveLeaderPrice(centerPrice);
        if (!double.IsFinite(leaderPrice) || leaderPrice <= 0.0
            || !double.IsFinite(rangePoints) || rangePoints <= 0.0)
        {
            enabled = false;
        }

        ulong update = ++_followerControlUpdateCounter;
        uint currentSequence = _followerControlAccessor.ReadUInt32(4);
        uint oddSequence = (currentSequence % 2u == 0u)
            ? currentSequence + 1u : currentSequence;
        uint evenSequence = oddSequence + 1u;

        _followerControlAccessor.Write(4, oddSequence);
        _followerControlAccessor.Write(0, FollowerControlLayoutVersion);
        _followerControlAccessor.Write(8, Process.GetCurrentProcess().Id);
        _followerControlAccessor.Write(12, enabled ? 1 : 0);
        _followerControlAccessor.Write(16, _leaderRecenterCommandId);
        _followerControlAccessor.Write(20, _leaderResetCommandId);
        _followerControlAccessor.Write(24, centerPrice);
        _followerControlAccessor.Write(32, rangePoints);
        _followerControlAccessor.Write(40, topPrice);
        _followerControlAccessor.Write(48, bottomPrice);
        _followerControlAccessor.Write(56, leaderPrice);
        _followerControlAccessor.Write(64, _lastBookTickSize);
        _followerControlAccessor.Write(72, (long)update);
        _followerControlAccessor.Write(80,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        byte[] symbolBytes = new byte[64];
        if (!string.IsNullOrWhiteSpace(symbol))
        {
            byte[] raw = Encoding.ASCII.GetBytes(symbol);
            Buffer.BlockCopy(raw, 0, symbolBytes, 0,
                Math.Min(raw.Length, symbolBytes.Length - 1));
        }
        _followerControlAccessor.WriteArray(88, symbolBytes, 0,
            symbolBytes.Length);
        _followerControlAccessor.Write(152, _leaderViewCommandId);
        _followerControlAccessor.Write(4, evenSequence);
    }

    private void PublishFollowerCenteredViewSnapshot(string symbol,
        double centerPrice)
    {
        if (IsLiteFollowerMode || centerPrice <= 0.0
            || !double.IsFinite(centerPrice))
        {
            return;
        }

        double rangePoints = Math.Clamp(_rangePoints, MinDomRangePoints,
            MaxDomRangePoints);
        if (rangePoints <= 0.0 || !double.IsFinite(rangePoints))
            return;

        double halfRange = rangePoints * 0.5;
        PublishFollowerControlSnapshot(enabled: true, symbol: symbol,
            centerPrice: centerPrice, rangePoints: rangePoints,
            topPrice: centerPrice + halfRange,
            bottomPrice: centerPrice - halfRange,
            leaderPriceOverride: centerPrice);
    }

    private void PublishFollowerRecenteredViewCommand(double centerPrice)
    {
        if (IsLiteFollowerMode || centerPrice <= 0.0
            || !double.IsFinite(centerPrice))
        {
            return;
        }

        ++_leaderRecenterCommandId;
        MarkLeaderViewChanged();
        _leaderFollowerCenterSnapshotActive = true;
        _leaderFollowerCenterSnapshotPrice = centerPrice;
        PublishFollowerCenteredViewSnapshot(_lastBookSymbol, centerPrice);
    }

    private void MarkLeaderViewChanged()
    {
        if (!IsLiteFollowerMode)
            ++_leaderViewCommandId;
    }

    private double LiveLeaderPrice(double fallbackCenter)
    {
        if (_lastBookBid > 0.0 && _lastBookAsk > 0.0)
            return (_lastBookBid + _lastBookAsk) * 0.5;
        if (_lastBookBid > 0.0)
            return _lastBookBid;
        if (_lastBookAsk > 0.0)
            return _lastBookAsk;
        return fallbackCenter;
    }

    private void ReadFollowerControlSnapshot()
    {
        if (!IsLiteFollowerMode)
            return;

        OpenFollowerControlMemoryIfNeeded(readWrite: false);
        if (_followerControlAccessor == null)
            return;

        try
        {
            uint seq1 = _followerControlAccessor.ReadUInt32(4);
            if ((seq1 & 1u) != 0)
                return;

            int layout = _followerControlAccessor.ReadInt32(0);
            int enabled = _followerControlAccessor.ReadInt32(12);
            uint recenterCommandId =
                (uint)_followerControlAccessor.ReadInt32(16);
            uint resetCommandId =
                (uint)_followerControlAccessor.ReadInt32(20);
            double leaderCenter = _followerControlAccessor.ReadDouble(24);
            double leaderRange = _followerControlAccessor.ReadDouble(32);
            double leaderPrice = _followerControlAccessor.ReadDouble(56);
            long unixMs = _followerControlAccessor.ReadInt64(80);
            string leaderSymbol = ReadAscii(_followerControlAccessor, 88, 64);
            uint viewCommandId =
                (uint)_followerControlAccessor.ReadInt32(152);
            uint seq2 = _followerControlAccessor.ReadUInt32(4);
            if (seq1 != seq2 || (seq2 & 1u) != 0)
                return;

            bool wasFresh = _followerControlFresh;
            long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                - unixMs;
            _followerControlFresh = layout == FollowerControlLayoutVersion
                && enabled != 0
                && ageMs >= 0
                && ageMs <= FollowerControlStaleMs
                && leaderPrice > 0.0
                && leaderCenter > 0.0
                && leaderRange > 0.0;
            if (!_followerControlFresh)
                return;

            _followerLeaderPrice = leaderPrice;
            _followerLeaderCenter = leaderCenter;
            _followerLeaderRange = leaderRange;
            _followerLeaderSymbol = leaderSymbol.Trim();
            _followerLeaderUnixMs = unixMs;
            if (!wasFresh || viewCommandId != _lastFollowerViewCommandId)
            {
                _lastFollowerViewCommandId = viewCommandId;
                _followerViewApplyPending = true;
            }

            if (resetCommandId != _lastFollowerResetCommandId)
            {
                _lastFollowerResetCommandId = resetCommandId;
                ResetRunningDelta(publishFollowerCommand: false);
            }

            if (recenterCommandId != _lastFollowerRecenterCommandId)
            {
                _lastFollowerRecenterCommandId = recenterCommandId;
                _followerViewApplyPending = true;
                _followerCenterScrollPending = true;
            }
        }
        catch
        {
            _followerControlFresh = false;
            _followerControlAccessor?.Dispose();
            _followerControlMapping?.Dispose();
            _followerControlAccessor = null;
            _followerControlMapping = null;
        }
    }

    private void ApplyFollowerScaleToCurrentMarket(double followerPrice)
    {
        if (!IsLiteFollowerMode || !_followerControlFresh
            || !_followerViewApplyPending)
            return;
        if (_followerLeaderPrice <= 0.0 || _followerLeaderRange <= 0.0
            || followerPrice <= 0.0 || !double.IsFinite(followerPrice))
        {
            return;
        }

        double priceRatio = followerPrice / _followerLeaderPrice;
        double scaledRange = _followerLeaderRange * priceRatio;
        scaledRange = Math.Clamp(scaledRange, MinDomRangePoints,
            MaxDomRangePoints);
        if (Math.Abs(scaledRange - _rangePoints) >= 0.01)
        {
            _rangePoints = scaledRange;
            RangePointsBox.Text = scaledRange.ToString("0.##");
        }

        if (_followerLeaderCenter <= 0.0
            || !double.IsFinite(_followerLeaderCenter))
        {
            return;
        }

        double leaderOffsetFromMarket =
            _followerLeaderCenter - _followerLeaderPrice;
        double targetCenter = followerPrice + leaderOffsetFromMarket
            * priceRatio;
        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        if (tickSize > 0.0)
            targetCenter = RoundToTick(targetCenter, tickSize);
        if (targetCenter <= 0.0 || !double.IsFinite(targetCenter))
            return;

        bool centerScrollPending = _followerCenterScrollPending;
        double threshold = tickSize > 0.0 ? tickSize * 0.25 : 0.01;
        if (_manualLadderCenter <= 0.0
            || Math.Abs(targetCenter - _manualLadderCenter) >= threshold)
        {
            _manualLadderCenter = targetCenter;
        }
        _lastLadderCenter = targetCenter;
        _ladderInitialized = true;
        _followerViewApplyPending = false;
        _followerCenterScrollPending = false;
        if (centerScrollPending)
            ScheduleCenterDepthScroll();
    }

    private void PublishScaleLinkFromVisibleDom(string symbol, double tickSize,
        double fallbackCenter)
    {
        if (TryGetVisibleDepthPriceRange(tickSize, out double topPrice,
            out double bottomPrice))
        {
            PublishScaleLinkTopBottom(enabled: true, symbol: symbol,
                centerPrice: (topPrice + bottomPrice) * 0.5,
                rangePoints: topPrice - bottomPrice,
                topPrice: topPrice, bottomPrice: bottomPrice);
            return;
        }

        PublishScaleLink(enabled: true, symbol: symbol,
            centerPrice: fallbackCenter, rangePoints: _rangePoints);
    }

    private bool TryGetVisibleDepthPriceRange(double tickSize,
        out double topPrice, out double bottomPrice)
    {
        topPrice = 0.0;
        bottomPrice = 0.0;
        if (DepthScroll == null || _ladderPrices.Count == 0
            || _ladderRowHeight <= 0.0 || tickSize <= 0.0)
        {
            return false;
        }

        double viewportHeight = DepthScroll.ViewportHeight > 0.0
            ? DepthScroll.ViewportHeight : DepthScroll.ActualHeight;
        if (viewportHeight <= 0.0)
            return false;

        double rowPoints = tickSize * Math.Max(1, _activeLadderRowTicks);
        if (rowPoints <= 0.0)
            return false;

        double ladderTopPrice = _ladderPrices[0];
        double scrollOffset = DepthScroll.VerticalOffset;
        double PriceForY(double y)
        {
            return ladderTopPrice - ((y - _ladderRowHeight * 0.5
                + scrollOffset) / _ladderRowHeight) * rowPoints;
        }

        double priceAtTop = PriceForY(0.0);
        double priceAtBottom = PriceForY(viewportHeight);
        topPrice = Math.Max(priceAtTop, priceAtBottom);
        bottomPrice = Math.Min(priceAtTop, priceAtBottom);
        return topPrice > bottomPrice;
    }

    private void OpenWorkingOrdersMemoryIfNeeded()
    {
        if (_workingOrdersAccessor != null)
            return;

        try
        {
            _workingOrdersMapping = MemoryMappedFile.OpenExisting(
                WorkingOrdersMappingName, MemoryMappedFileRights.Read);
            _workingOrdersAccessor = _workingOrdersMapping.CreateViewAccessor(
                0, WorkingOrdersMappingSize, MemoryMappedFileAccess.Read);
        }
        catch
        {
            _workingOrdersAccessor?.Dispose();
            _workingOrdersMapping?.Dispose();
            _workingOrdersAccessor = null;
            _workingOrdersMapping = null;
        }
    }

    private void OpenBookMemoryIfNeeded()
    {
        if (_bookAccessor != null)
            return;

        if (TryOpenBookMemory(ChannelMappingName(BookMappingName),
            BookMappingSize,
            BookLevelCount, BookLayoutVersion, BookLevelSize))
        {
            return;
        }

        int v5Size = BookHeaderSize + BookLevelCount * BookV5LevelSize;
        TryOpenBookMemory(ChannelMappingName(BookV5MappingName), v5Size,
            BookLevelCount, BookV5LayoutVersion, BookV5LevelSize);

        if (_bookAccessor != null)
            return;

        int v4Size = BookHeaderSize + BookLevelCount * BookV4LevelSize;
        TryOpenBookMemory(ChannelMappingName(BookV4MappingName), v4Size,
            BookLevelCount, BookV4LayoutVersion, BookV4LevelSize);

        if (_bookAccessor != null)
            return;

        int fallbackSize = BookHeaderSize
            + BookFallbackLevelCount * BookFallbackLevelSize;
        TryOpenBookMemory(ChannelMappingName(BookFallbackMappingName),
            fallbackSize,
            BookFallbackLevelCount, BookFallbackLayoutVersion,
            BookFallbackLevelSize);

        if (_bookAccessor != null)
            return;

        int v2Size = BookHeaderSize
            + BookFallbackLevelCount * BookV2LevelSize;
        TryOpenBookMemory(ChannelMappingName(BookV2MappingName), v2Size,
            BookFallbackLevelCount, BookV2LayoutVersion,
            BookV2LevelSize);

        if (_bookAccessor != null)
            return;

        int legacySize = BookHeaderSize
            + BookLegacyLevelCount * BookV2LevelSize;
        TryOpenBookMemory(ChannelMappingName(BookLegacyMappingName),
            legacySize,
            BookLegacyLevelCount, BookLegacyLayoutVersion,
            BookV2LevelSize);
    }

    private bool TryOpenBookMemory(string mappingName, int mappingSize,
        int levelCount, int layoutVersion, int levelSize)
    {
        try
        {
            _bookMapping = MemoryMappedFile.OpenExisting(mappingName,
                MemoryMappedFileRights.Read);
            _bookAccessor = _bookMapping.CreateViewAccessor(0,
                mappingSize, MemoryMappedFileAccess.Read);
            _bookMappedLevelCount = levelCount;
            _bookMappedLayoutVersion = layoutVersion;
            _bookMappedLevelSize = levelSize;
            return true;
        }
        catch
        {
            _bookAccessor?.Dispose();
            _bookMapping?.Dispose();
            _bookAccessor = null;
            _bookMapping = null;
            return false;
        }
    }

    private void CloseBookMemory()
    {
        _bookAccessor?.Dispose();
        _bookMapping?.Dispose();
        _bookAccessor = null;
        _bookMapping = null;
        _bookMappedLevelCount = BookLevelCount;
        _bookMappedLayoutVersion = BookLayoutVersion;
        _bookMappedLevelSize = BookLevelSize;
    }

    private List<double> ReadMboOrders(long offset)
    {
        List<double> orders = new(MboTagsPerSide);
        if (_bookAccessor == null)
            return orders;

        for (int i = 0; i < MboTagsPerSide; ++i)
        {
            double qty = _bookAccessor.ReadDouble(offset + i * 8);
            if (qty > 0.0 && double.IsFinite(qty))
                orders.Add(qty);
        }

        if (orders.Count > 1)
            orders.Sort((left, right) => right.CompareTo(left));
        return orders;
    }

    private void OpenTapeMemoryIfNeeded()
    {
        if (_tapeAccessor != null)
            return;

        try
        {
            _tapeMapping = MemoryMappedFile.OpenExisting(
                ChannelMappingName(TapeMappingName), MemoryMappedFileRights.Read);
            _tapeAccessor = _tapeMapping.CreateViewAccessor(0,
                TapeMappingSize, MemoryMappedFileAccess.Read);
        }
        catch
        {
            CloseTapeMemory();
        }
    }

    private void OpenDisplayBubblesMemoryIfNeeded()
    {
        if (_displayBubblesAccessor != null)
            return;

        try
        {
            _displayBubblesMapping = MemoryMappedFile.OpenExisting(
                ChannelMappingName(DisplayBubblesMappingName),
                MemoryMappedFileRights.Read);
            _displayBubblesAccessor =
                _displayBubblesMapping.CreateViewAccessor(0,
                    DisplayBubblesMappingSize, MemoryMappedFileAccess.Read);
        }
        catch
        {
            CloseDisplayBubblesMemory();
        }
    }

    private void CloseDisplayBubblesMemory()
    {
        _displayBubblesAccessor?.Dispose();
        _displayBubblesMapping?.Dispose();
        _displayBubblesAccessor = null;
        _displayBubblesMapping = null;
        _displayBubbleScratch.Clear();
        _displayZoneScratch.Clear();
    }

    private void CloseTapeMemory()
    {
        _tapeAccessor?.Dispose();
        _tapeMapping?.Dispose();
        _tapeAccessor = null;
        _tapeMapping = null;
        _lastTapeUnixMs = 0;
        _latestTapeDateTimeMs = 0;
        _lastTapeCount = 0;
        _lastTapeHeaderCount = -1;
        _lastTapeSequence = 0;
        _tapeByTick.Clear();
        _pendingRunningDeltaByTick.Clear();
        ClearRunningDeltaTotals();
    }

    private void OpenLabelsMemoryIfNeeded()
    {
        if (_labelsAccessor != null)
            return;

        string channelMapping = ChannelMappingName(LabelsMappingName);
        if (TryOpenLabelsMemory(channelMapping))
            return;

        if (!string.Equals(channelMapping, LabelsMappingName,
                StringComparison.OrdinalIgnoreCase))
        {
            TryOpenLabelsMemory(LabelsMappingName);
        }
    }

    private bool TryOpenLabelsMemory(string mappingName)
    {
        try
        {
            _labelsMapping = MemoryMappedFile.OpenExisting(mappingName,
                MemoryMappedFileRights.Read);
            _labelsAccessor = _labelsMapping.CreateViewAccessor(0,
                LabelsMappingSize, MemoryMappedFileAccess.Read);
            string mappedSymbol = ReadAscii(_labelsAccessor, 32, 32).Trim();
            if (!SymbolsLikelyMatch(mappedSymbol, _lastBookSymbol))
            {
                CloseLabelsMemory();
                return false;
            }
            _labelsOpenedMappingName = mappingName;
            return true;
        }
        catch
        {
            CloseLabelsMemory();
            return false;
        }
    }

    private void CloseLabelsMemory()
    {
        _labelsAccessor?.Dispose();
        _labelsMapping?.Dispose();
        _labelsAccessor = null;
        _labelsMapping = null;
        _labelsOpenedMappingName = "";
        _labelsByTick.Clear();
    }

    private void ReadLabelsSnapshot(double tickSize)
    {
        OpenLabelsMemoryIfNeeded();
        if (_labelsAccessor == null)
        {
            _labelsByTick.Clear();
            return;
        }

        try
        {
            uint seq1 = _labelsAccessor.ReadUInt32(4);
            if ((seq1 & 1u) != 0)
                return;

            int layout = _labelsAccessor.ReadInt32(0);
            int enabled = _labelsAccessor.ReadInt32(8);
            int count = Math.Clamp(_labelsAccessor.ReadInt32(12), 0,
                LabelSlotCount);
            double mappedTickSize = _labelsAccessor.ReadDouble(24);
            double effectiveTickSize = tickSize > 0.0
                ? tickSize
                : (mappedTickSize > 0.0 ? mappedTickSize : 0.25);
            string mappedSymbol = ReadAscii(_labelsAccessor, 32, 32).Trim();

            if (layout != LabelsLayoutVersion || enabled == 0)
            {
                _labelsByTick.Clear();
                return;
            }
            if (!SymbolsLikelyMatch(mappedSymbol, _lastBookSymbol))
            {
                CloseLabelsMemory();
                return;
            }

            Dictionary<long, List<DomLevelLabel>> next = new();
            for (int i = 0; i < count; ++i)
            {
                long offset = LabelsHeaderSize + i * LabelSlotSize;
                double price = _labelsAccessor.ReadDouble(offset);
                int kind = _labelsAccessor.ReadInt32(offset + 8);
                int strength = _labelsAccessor.ReadInt32(offset + 12);
                string label = ReadAscii(_labelsAccessor, offset + 16, 32)
                    .Trim();
                int colorRgb = _labelsAccessor.ReadInt32(offset + 48);
                if (price <= 0.0 || label.Length == 0)
                    continue;

                long tick = PriceToTick(price, effectiveTickSize);
                if (!next.TryGetValue(tick, out List<DomLevelLabel>? labels))
                {
                    labels = new List<DomLevelLabel>(2);
                    next[tick] = labels;
                }
                labels.Add(new DomLevelLabel(price, label, kind, strength,
                    colorRgb));
            }

            uint seq2 = _labelsAccessor.ReadUInt32(4);
            if (seq1 != seq2 || (seq2 & 1u) != 0)
                return;

            _labelsByTick.Clear();
            foreach (KeyValuePair<long, List<DomLevelLabel>> pair in next)
                _labelsByTick[pair.Key] = pair.Value;
        }
        catch
        {
            CloseLabelsMemory();
        }
    }

    private string LabelsTextForBucket(long tick, int rowTicks,
        out int colorRgb)
    {
        colorRgb = 0;
        if (_labelsByTick.Count == 0)
            return "";

        List<string> labels = new();
        int bestStrength = int.MinValue;
        int width = Math.Max(1, rowTicks);
        for (long t = tick; t < tick + width; ++t)
        {
            if (!_labelsByTick.TryGetValue(t, out List<DomLevelLabel>? row))
                continue;

            foreach (DomLevelLabel label in row)
            {
                if (label.Strength > bestStrength)
                {
                    bestStrength = label.Strength;
                    colorRgb = DomLevelColorRef(label, qqq: false);
                }
                labels.Add(DomLevelDisplayText(label.Text, qqq: false));
            }
        }

        return labels.Count == 0 ? "" : string.Join(" ", labels);
    }

    private void OpenQqqLevelsMemoryIfNeeded()
    {
        if (_qqqLevelsAccessor != null)
            return;

        string channelMapping = ChannelMappingName(EtfLevelsMappingName);
        if (TryOpenQqqLevelsMemory(channelMapping))
            return;
        if (!string.Equals(channelMapping, EtfLevelsMappingName,
                StringComparison.OrdinalIgnoreCase)
            && TryOpenQqqLevelsMemory(EtfLevelsMappingName))
        {
            return;
        }
        TryOpenQqqLevelsMemory(LegacyQqqLevelsMappingName);
    }

    private bool TryOpenQqqLevelsMemory(string mappingName)
    {
        try
        {
            _qqqLevelsMapping = MemoryMappedFile.OpenExisting(
                mappingName, MemoryMappedFileRights.Read);
            _qqqLevelsAccessor = _qqqLevelsMapping.CreateViewAccessor(0,
                LabelsMappingSize, MemoryMappedFileAccess.Read);
            string mappedSymbol =
                ReadAscii(_qqqLevelsAccessor, 32, 32).Trim();
            if (!SymbolsLikelyMatch(mappedSymbol, _lastBookSymbol))
            {
                CloseQqqLevelsMemory();
                return false;
            }
            _qqqLevelsOpenedMappingName = mappingName;
            return true;
        }
        catch
        {
            CloseQqqLevelsMemory();
            return false;
        }
    }

    private void CloseQqqLevelsMemory()
    {
        _qqqLevelsAccessor?.Dispose();
        _qqqLevelsMapping?.Dispose();
        _qqqLevelsAccessor = null;
        _qqqLevelsMapping = null;
        _qqqLevelsOpenedMappingName = "";
        _qqqLevelsByTick.Clear();
    }

    private void ReadQqqLevelsSnapshot(double tickSize)
    {
        OpenQqqLevelsMemoryIfNeeded();
        if (_qqqLevelsAccessor == null)
        {
            _qqqLevelsByTick.Clear();
            return;
        }

        try
        {
            uint seq1 = _qqqLevelsAccessor.ReadUInt32(4);
            if ((seq1 & 1u) != 0)
                return;

            int layout = _qqqLevelsAccessor.ReadInt32(0);
            int enabled = _qqqLevelsAccessor.ReadInt32(8);
            int count = Math.Clamp(_qqqLevelsAccessor.ReadInt32(12), 0,
                LabelSlotCount);
            double mappedTickSize = _qqqLevelsAccessor.ReadDouble(24);
            double effectiveTickSize = tickSize > 0.0
                ? tickSize
                : (mappedTickSize > 0.0 ? mappedTickSize : 0.25);
            string mappedSymbol =
                ReadAscii(_qqqLevelsAccessor, 32, 32).Trim();

            if (layout != LabelsLayoutVersion || enabled == 0)
            {
                _qqqLevelsByTick.Clear();
                return;
            }
            if (!SymbolsLikelyMatch(mappedSymbol, _lastBookSymbol))
            {
                CloseQqqLevelsMemory();
                return;
            }

            Dictionary<long, List<DomLevelLabel>> next = new();
            for (int i = 0; i < count; ++i)
            {
                long offset = LabelsHeaderSize + i * LabelSlotSize;
                double price = _qqqLevelsAccessor.ReadDouble(offset);
                int kind = _qqqLevelsAccessor.ReadInt32(offset + 8);
                int strength = _qqqLevelsAccessor.ReadInt32(offset + 12);
                string label = ReadAscii(_qqqLevelsAccessor, offset + 16, 32)
                    .Trim();
                int colorRgb = _qqqLevelsAccessor.ReadInt32(offset + 48);
                if (price <= 0.0 || label.Length == 0)
                    continue;

                long rowTick = PriceToTick(price, effectiveTickSize);
                if (!next.TryGetValue(rowTick,
                        out List<DomLevelLabel>? labels))
                {
                    labels = new List<DomLevelLabel>(2);
                    next[rowTick] = labels;
                }
                labels.Add(new DomLevelLabel(price, label, kind, strength,
                    colorRgb));
            }

            uint seq2 = _qqqLevelsAccessor.ReadUInt32(4);
            if (seq1 != seq2 || (seq2 & 1u) != 0)
                return;

            _qqqLevelsByTick.Clear();
            foreach (KeyValuePair<long, List<DomLevelLabel>> pair in next)
                _qqqLevelsByTick[pair.Key] = pair.Value;
        }
        catch
        {
            CloseQqqLevelsMemory();
        }
    }

    private string QqqTextForBucket(long tick, int rowTicks, out int colorRgb)
    {
        colorRgb = 0;
        if (_qqqLevelsByTick.Count == 0)
            return "";

        List<DomLevelLabel> best = new();
        int bestStrength = int.MinValue;
        int width = Math.Max(1, rowTicks);
        for (long t = tick; t < tick + width; ++t)
        {
            if (!_qqqLevelsByTick.TryGetValue(t,
                    out List<DomLevelLabel>? row))
            {
                continue;
            }

            foreach (DomLevelLabel level in row)
            {
                if (level.Strength > bestStrength)
                {
                    best.Clear();
                    bestStrength = level.Strength;
                    colorRgb = DomLevelColorRef(level, qqq: true);
                }
                if (level.Strength == bestStrength)
                    best.Add(level);
            }
        }

        if (best.Count == 0)
            return "";

        List<string> labels = new();
        foreach (DomLevelLabel level in best)
            labels.Add(DomLevelDisplayText(level.Text, qqq: true));
        return string.Join(" ", labels);
    }

    private ScalpAvgSnapshot? TryReadScalpAvgSnapshot()
    {
        try
        {
            if (_scalpAvgAccessor == null)
            {
                _scalpAvgMapping = MemoryMappedFile.OpenExisting(
                    ScalpAvgMappingName, MemoryMappedFileRights.Read);
                _scalpAvgAccessor = _scalpAvgMapping.CreateViewAccessor(0,
                    ScalpAvgMappingSize, MemoryMappedFileAccess.Read);
            }

            uint seq1 = _scalpAvgAccessor.ReadUInt32(4);
            if ((seq1 & 1u) != 0)
                return null;
            int layout = _scalpAvgAccessor.ReadInt32(0);
            int enabled = _scalpAvgAccessor.ReadInt32(8);
            if (layout != ScalpAvgLayoutVersion || enabled == 0)
                return null;

            uint flags = _scalpAvgAccessor.ReadUInt32(12);
            long updateMs = _scalpAvgAccessor.ReadInt64(24);
            long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
                - updateMs;
            if (updateMs <= 0 || ageMs < -250
                || ageMs > ScalpAvgActiveStaleMs)
                return null;

            string symbol = ReadAscii(_scalpAvgAccessor, 32, 32).Trim();
            if (!SymbolsLikelyMatch(symbol, _lastBookSymbol))
                return null;

            double effectiveAvg = _scalpAvgAccessor.ReadDouble(136);
            int syntheticQty = _scalpAvgAccessor.ReadInt32(160);
            if (effectiveAvg <= 0.0 || syntheticQty == 0)
                return null;

            int stepCount = Math.Clamp(_scalpAvgAccessor.ReadInt32(184), 0,
                ScalpAvgStepCount);
            ScalpAvgSnapshot snapshot = new()
            {
                Symbol = symbol,
                EffectiveAvgPrice = effectiveAvg,
                GrossAvgPrice = _scalpAvgAccessor.ReadDouble(128),
                CoreAvgPrice = _scalpAvgAccessor.ReadDouble(120),
                BankedCreditCurrency = _scalpAvgAccessor.ReadDouble(144),
                SyntheticSignedQty = syntheticQty,
                SierraSignedQty = _scalpAvgAccessor.ReadInt32(164),
                CoreQty = _scalpAvgAccessor.ReadInt32(168),
                OpenScalpQty = _scalpAvgAccessor.ReadInt32(172),
                FallbackUnverified = (flags & 2u) != 0,
                SyncMismatch = (flags & 4u) != 0
            };

            for (int i = 0; i < stepCount; ++i)
            {
                long offset = ScalpAvgHeaderSize + i * ScalpAvgStepSize;
                long timeMs = _scalpAvgAccessor.ReadInt64(offset);
                double stepAvg = _scalpAvgAccessor.ReadDouble(offset + 8);
                if (timeMs <= 0 || stepAvg <= 0.0)
                    continue;
                snapshot.Steps.Add(new ScalpAvgStep(timeMs, stepAvg,
                    _scalpAvgAccessor.ReadDouble(offset + 16),
                    _scalpAvgAccessor.ReadDouble(offset + 24),
                    _scalpAvgAccessor.ReadDouble(offset + 32),
                    _scalpAvgAccessor.ReadInt32(offset + 40),
                    _scalpAvgAccessor.ReadInt32(offset + 44),
                    _scalpAvgAccessor.ReadInt32(offset + 48),
                    _scalpAvgAccessor.ReadUInt32(offset + 52),
                    _scalpAvgAccessor.ReadUInt32(offset + 56)));
            }

            uint seq2 = _scalpAvgAccessor.ReadUInt32(4);
            if (seq1 != seq2 || (seq2 & 1u) != 0)
                return null;
            return snapshot;
        }
        catch
        {
            _scalpAvgAccessor?.Dispose();
            _scalpAvgMapping?.Dispose();
            _scalpAvgAccessor = null;
            _scalpAvgMapping = null;
            return null;
        }
    }

    private static bool SymbolsLikelyMatch(string feedSymbol, string bookSymbol)
    {
        if (string.IsNullOrWhiteSpace(feedSymbol)
            || string.IsNullOrWhiteSpace(bookSymbol))
            return true;
        if (string.Equals(feedSymbol, bookSymbol,
                StringComparison.OrdinalIgnoreCase))
            return true;

        static string Root(string symbol)
        {
            int dot = symbol.IndexOf('.');
            string root = dot > 0 ? symbol[..dot] : symbol;
            root = root.Trim().ToUpperInvariant();
            if (root.StartsWith("MNQ", StringComparison.Ordinal))
                return "NQ";
            if (root.StartsWith("NQ", StringComparison.Ordinal))
                return "NQ";
            if (root.StartsWith("MES", StringComparison.Ordinal))
                return "ES";
            if (root.StartsWith("ES", StringComparison.Ordinal))
                return "ES";
            return root;
        }

        return Root(feedSymbol) == Root(bookSymbol);
    }

    private bool IsExpectedLiteBookSymbol(string symbol)
    {
        if (!IsLiteFollowerMode)
            return true;

        string channel = SanitizeMappingSuffix(_marketDataChannelSuffix);
        if (channel.Length == 0)
            return true;

        string root = FuturesRoot(symbol);
        if (channel == "ES")
            return root == "ES" || root == "MES";

        return root == channel;
    }

    private static string FuturesRoot(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            return "";

        int dot = symbol.IndexOf('.');
        string root = dot > 0 ? symbol[..dot] : symbol;
        root = root.Trim().ToUpperInvariant();
        while (root.Length > 0 && char.IsDigit(root[^1]))
            root = root[..^1];
        if (root.Length > 1)
        {
            char month = root[^1];
            if ("FGHJKMNQUVXZ".IndexOf(month) >= 0)
                root = root[..^1];
        }
        return root;
    }

    private void OpenMarketStatsMemoryIfNeeded()
    {
        if (_marketStatsAccessor != null)
            return;

        try
        {
            _marketStatsMapping = MemoryMappedFile.OpenExisting(
                MarketStatsMappingName, MemoryMappedFileRights.Read);
            _marketStatsAccessor = _marketStatsMapping.CreateViewAccessor(0,
                MarketStatsMappingSize, MemoryMappedFileAccess.Read);
        }
        catch
        {
            CloseMarketStatsMemory();
        }
    }

    private void CloseMarketStatsMemory()
    {
        _marketStatsAccessor?.Dispose();
        _marketStatsMapping?.Dispose();
        _marketStatsAccessor = null;
        _marketStatsMapping = null;
    }

    private List<MarketStatsRow> ReadMarketStatsSnapshot(string symbol)
    {
        OpenMarketStatsMemoryIfNeeded();
        if (_marketStatsAccessor == null)
            return new List<MarketStatsRow>(0);

        try
        {
            uint layout = _marketStatsAccessor.ReadUInt32(0);
            uint slotCount = _marketStatsAccessor.ReadUInt32(4);
            if (layout != MarketStatsLayoutVersion
                || slotCount < MarketStatsSlotCount)
            {
                CloseMarketStatsMemory();
                return new List<MarketStatsRow>(0);
            }

            List<MarketStatsRow> rows = new(5);
            int[] sourceSeconds = { 60, 300, 900, 1800, 3600 };
            foreach (int seconds in sourceSeconds)
            {
                if (TryReadMarketStatsSlot(seconds, symbol,
                        out MarketStatsRow row))
                {
                    rows.Add(row);
                }
            }
            return rows;
        }
        catch
        {
            CloseMarketStatsMemory();
            return new List<MarketStatsRow>(0);
        }
    }

    private bool TryReadMarketStatsSlot(int sourceSeconds, string chartSymbol,
        out MarketStatsRow row)
    {
        row = default;
        if (_marketStatsAccessor == null)
            return false;

        int slotIndex = sourceSeconds switch
        {
            60 => 2,
            300 => 3,
            900 => 4,
            1800 => 5,
            3600 => 6,
            _ => -1
        };
        if (slotIndex < 0)
            return false;

        long offset = MarketStatsHeaderSize
            + slotIndex * MarketStatsSlotSize;
        uint seq1 = _marketStatsAccessor.ReadUInt32(offset);
        if ((seq1 & 1u) != 0)
            return false;

        uint enabled = _marketStatsAccessor.ReadUInt32(offset + 4);
        long heartbeatMs = _marketStatsAccessor.ReadInt64(offset + 24);
        int actualSeconds = _marketStatsAccessor.ReadInt32(offset + 32);
        int perBarCount = _marketStatsAccessor.ReadInt32(offset + 56);
        double ReadStat(int byteOffset) =>
            _marketStatsAccessor.ReadDouble(offset + byteOffset);
        double rangeMean = _marketStatsAccessor.ReadDouble(offset + 64);
        double rangePlus1 = ReadStat(72);
        double rangePlus2 = ReadStat(80);
        double upsideMean = ReadStat(88);
        double upsidePlus1 = ReadStat(96);
        double upsidePlus2 = ReadStat(104);
        double downsideMean = ReadStat(112);
        double downsidePlus1 = ReadStat(120);
        double downsidePlus2 = ReadStat(128);
        double netDeltaMean = ReadStat(136);
        double netDeltaPlus1 = ReadStat(144);
        double netDeltaPlus2 = ReadStat(152);
        double buyingMean = ReadStat(160);
        double buyingPlus1 = ReadStat(168);
        double buyingPlus2 = ReadStat(176);
        double sellingMean = ReadStat(184);
        double sellingPlus1 = ReadStat(192);
        double sellingPlus2 = ReadStat(200);
        double rangeMiddle = ReadStat(208);
        double rangeTop10 = ReadStat(216);
        double rangeTop5 = ReadStat(224);
        double rangeTop3 = ReadStat(232);
        double upsideMiddle = ReadStat(240);
        double upsideTop10 = ReadStat(248);
        double upsideTop5 = ReadStat(256);
        double upsideTop3 = ReadStat(264);
        double downsideMiddle = ReadStat(272);
        double downsideTop10 = ReadStat(280);
        double downsideTop5 = ReadStat(288);
        double downsideTop3 = ReadStat(296);
        double currentOpen = ReadStat(304);
        int currentOpenStatus = _marketStatsAccessor.ReadInt32(offset + 320);
        string slotSymbol = ReadAscii(_marketStatsAccessor, offset + 324, 64);

        uint seq2 = _marketStatsAccessor.ReadUInt32(offset);
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long heartbeatAgeMs = heartbeatMs > 0 ? nowMs - heartbeatMs : 0;
        string rejectReason = "";
        if (seq1 != seq2 || (seq2 & 1u) != 0)
            rejectReason = "sequence";
        else if (enabled == 0)
            rejectReason = "disabled";
        else if (actualSeconds != sourceSeconds)
            rejectReason = "source-seconds";
        else if (perBarCount <= 0)
            rejectReason = "empty-count";
        else if (!MarketStatsSymbolsMatch(chartSymbol, slotSymbol))
            rejectReason = "symbol";
        else if (!double.IsFinite(rangeMean))
            rejectReason = "range";
        else if (!double.IsFinite(netDeltaMean))
            rejectReason = "delta";

        if (rejectReason.Length > 0)
        {
            AuditMarketStatsSlot(sourceSeconds, false, rejectReason,
                chartSymbol, slotSymbol, enabled, heartbeatMs,
                heartbeatAgeMs, actualSeconds, perBarCount, currentOpen,
                currentOpenStatus, rangeMean);
            return false;
        }

        bool fresh = heartbeatMs > 0
            && Math.Abs(nowMs - heartbeatMs) <= 60000.0;
        AuditMarketStatsSlot(sourceSeconds, true,
            fresh ? "ok" : "stale", chartSymbol, slotSymbol, enabled,
            heartbeatMs, heartbeatAgeMs, actualSeconds, perBarCount,
            currentOpen, currentOpenStatus, rangeMean);
        row = new MarketStatsRow(sourceSeconds,
            MarketStatsLabel(sourceSeconds), rangeMean, rangePlus1,
            rangePlus2, upsideMean, upsidePlus1, upsidePlus2, downsideMean,
            downsidePlus1, downsidePlus2, netDeltaMean, netDeltaPlus1,
            netDeltaPlus2, buyingMean, buyingPlus1, buyingPlus2, sellingMean,
            sellingPlus1, sellingPlus2, rangeMiddle, rangeTop10, rangeTop5,
            rangeTop3, upsideMiddle, upsideTop10, upsideTop5, upsideTop3,
            downsideMiddle, downsideTop10, downsideTop5, downsideTop3,
            currentOpen, currentOpenStatus, perBarCount, fresh);
        return true;
    }

    private static string MarketStatsLabel(int sourceSeconds)
    {
        return sourceSeconds switch
        {
            60 => "1m",
            300 => "5m",
            900 => "15m",
            1800 => "30m",
            3600 => "60m",
            _ => "?"
        };
    }

    private static bool MarketStatsSymbolsMatch(string chartSymbol,
        string statsSymbol)
    {
        string chart = NormalizeMarketStatsSymbol(chartSymbol);
        string stats = NormalizeMarketStatsSymbol(statsSymbol);
        return chart.Length == 0 || stats.Length == 0
            || string.Equals(chart, stats, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeMarketStatsSymbol(string symbol)
    {
        string s = symbol.Trim();
        int dot = s.IndexOf('.');
        if (dot > 0)
            s = s[..dot];
        int bracket = s.IndexOf(' ');
        if (bracket > 0)
            s = s[..bracket];
        if (s.StartsWith("MNQ", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("MES", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("MYM", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("MGC", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("MCL", StringComparison.OrdinalIgnoreCase))
        {
            s = s[1..];
        }
        return s;
    }

    private static string CsvSafe(string value)
    {
        return value.Replace("\"", "\"\"").Replace(",", ";");
    }

    private void AuditMarketStatsSlot(int sourceSeconds, bool accepted,
        string reason, string chartSymbol, string slotSymbol, uint enabled,
        long heartbeatMs, long heartbeatAgeMs, int actualSeconds,
        int perBarCount, double currentOpen, int currentOpenStatus,
        double rangeMean)
    {
        if (!EnableMarketStatsAuditLogging)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (_lastMarketStatsAuditBySource.TryGetValue(sourceSeconds,
                out long lastMs)
            && nowMs - lastMs < 1000)
        {
            return;
        }
        _lastMarketStatsAuditBySource[sourceSeconds] = nowMs;

        try
        {
            string line = string.Join(",",
                nowMs.ToString(CultureInfo.InvariantCulture),
                sourceSeconds.ToString(CultureInfo.InvariantCulture),
                accepted ? "1" : "0",
                reason,
                CsvSafe(chartSymbol),
                CsvSafe(slotSymbol),
                enabled.ToString(CultureInfo.InvariantCulture),
                heartbeatMs.ToString(CultureInfo.InvariantCulture),
                heartbeatAgeMs.ToString(CultureInfo.InvariantCulture),
                actualSeconds.ToString(CultureInfo.InvariantCulture),
                perBarCount.ToString(CultureInfo.InvariantCulture),
                currentOpen.ToString("0.########",
                    CultureInfo.InvariantCulture),
                currentOpenStatus.ToString(CultureInfo.InvariantCulture),
                rangeMean.ToString("0.########",
                    CultureInfo.InvariantCulture));
            File.AppendAllText(WpfMarketStatsAuditPath, line + Environment.NewLine);
        }
        catch
        {
        }
    }

    private bool ReadDisplayBubblesSnapshot()
    {
        OpenDisplayBubblesMemoryIfNeeded();
        if (_displayBubblesAccessor == null)
            return false;

        try
        {
            uint seq1 = _displayBubblesAccessor.ReadUInt32(4);
            if ((seq1 & 1u) != 0)
                return _displayBubbleScratch.Count > 0;

            uint layoutVersion = _displayBubblesAccessor.ReadUInt32(0);
            if (layoutVersion != DisplayBubblesLayoutVersion)
                return false;

            int count = Math.Clamp(
                (int)_displayBubblesAccessor.ReadUInt32(8), 0,
                DisplayBubbleCount);
            int zoneCount = Math.Clamp(
                (int)_displayBubblesAccessor.ReadUInt32(16), 0,
                DisplayZoneCount);

            List<DisplayBubblePrint> bubbles = new(count);
            for (int i = 0; i < count; ++i)
            {
                int offset = DisplayBubblesHeaderSize
                    + i * DisplayBubbleSlotSize;
                uint sequence = _displayBubblesAccessor.ReadUInt32(offset);
                int side = _displayBubblesAccessor.ReadInt32(offset + 4);
                double price = _displayBubblesAccessor.ReadDouble(offset + 8);
                double volume = _displayBubblesAccessor.ReadDouble(offset + 16);
                long dateTimeMs = _displayBubblesAccessor.ReadInt64(offset + 24);
                int tradeCount = _displayBubblesAccessor.ReadInt32(offset + 32);
                int firstSerial = _displayBubblesAccessor.ReadInt32(offset + 36);
                int lastSerial = _displayBubblesAccessor.ReadInt32(offset + 40);
                int columnIndex = _displayBubblesAccessor.ReadInt32(offset + 44);
                if (sequence == 0 || side == 0 || price <= 0.0
                    || volume <= 0.0)
                    continue;

                bubbles.Add(new DisplayBubblePrint(sequence, side, price,
                    volume, dateTimeMs, Math.Max(1, tradeCount), firstSerial,
                    lastSerial, Math.Max(0, columnIndex)));
            }

            int zoneBase = DisplayBubblesHeaderSize
                + DisplayBubbleCount * DisplayBubbleSlotSize;
            List<DisplayZoneSnapshot> zones = new(zoneCount);
            for (int i = 0; i < zoneCount; ++i)
            {
                int offset = zoneBase + i * DisplayZoneSlotSize;
                int zoneType = _displayBubblesAccessor.ReadInt32(offset);
                int direction = _displayBubblesAccessor.ReadInt32(offset + 8);
                double low = _displayBubblesAccessor.ReadDouble(offset + 16);
                double high = _displayBubblesAccessor.ReadDouble(offset + 24);
                double level1382 =
                    _displayBubblesAccessor.ReadDouble(offset + 32);
                double level1618 =
                    _displayBubblesAccessor.ReadDouble(offset + 40);
                double level2000 =
                    _displayBubblesAccessor.ReadDouble(offset + 48);
                if (zoneType <= 0)
                    continue;

                zones.Add(new DisplayZoneSnapshot(zoneType, direction, low,
                    high, level1382, level1618, level2000));
            }

            uint seq2 = _displayBubblesAccessor.ReadUInt32(4);
            if (seq1 != seq2 || (seq2 & 1u) != 0)
                return _displayBubbleScratch.Count > 0;

            _displayBubbleScratch.Clear();
            _displayBubbleScratch.AddRange(bubbles);
            _displayZoneScratch.Clear();
            _displayZoneScratch.AddRange(zones);
            return _displayBubbleScratch.Count > 0;
        }
        catch
        {
            CloseDisplayBubblesMemory();
            return false;
        }
    }

    private void ResetRunningDelta(bool publishFollowerCommand = true)
    {
        if (publishFollowerCommand && !IsLiteFollowerMode)
            ++_leaderResetCommandId;

        double beforeResetMax = CurrentRunningDeltaAbsMax();
        if (beforeResetMax >= RunningDeltaBaselineMin)
        {
            _runningDeltaScaleBaseline = Math.Clamp(beforeResetMax,
                RunningDeltaBaselineMin, RunningDeltaBaselineMax);
        }

        _runningDeltaByTick.Clear();
        _pendingRunningDeltaByTick.Clear();
        ClearRunningDeltaTotals();
        _runningDeltaResetPending = true;
        _lastRunningDeltaTapeSequence = _lastTapeSequence;
        if (_rowStateValid.Length > 0)
            Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
        _lastOrderBridgeStatus = "DELTA reset";
        RefreshDepth();
    }

    private void ClearRunningDeltaTotals()
    {
        _runningDeltaBuyVolume = 0.0;
        _runningDeltaSellVolume = 0.0;
    }

    private readonly struct RecentBidAskScaleSample
    {
        public RecentBidAskScaleSample(long unixMs, double bidSideMax,
            double askSideMax)
        {
            UnixMs = unixMs;
            BidSideMax = bidSideMax;
            AskSideMax = askSideMax;
        }

        public long UnixMs { get; }
        public double BidSideMax { get; }
        public double AskSideMax { get; }
    }

    private double UpdateRecentBidAskScaleBaseline(long nowMs,
        double bidSideMax, double askSideMax)
    {
        double sideMax = Math.Max(bidSideMax, askSideMax);
        if (sideMax >= RecentBidAskBaselineMin)
        {
            _recentBidAskScaleSamples.Enqueue(
                new RecentBidAskScaleSample(nowMs, bidSideMax, askSideMax));
        }

        long cutoffMs = nowMs - RecentBidAskScaleWindowMs;
        while (_recentBidAskScaleSamples.Count > 0
            && (_recentBidAskScaleSamples.Peek().UnixMs < cutoffMs
                || _recentBidAskScaleSamples.Count > RecentBidAskScaleSampleCap))
        {
            _recentBidAskScaleSamples.Dequeue();
        }

        if (_recentBidAskScaleSamples.Count <= 0)
            return _recentBidAskScaleBaseline;

        double bidSum = 0.0;
        double askSum = 0.0;
        int count = 0;
        foreach (RecentBidAskScaleSample sample in _recentBidAskScaleSamples)
        {
            bidSum += sample.BidSideMax;
            askSum += sample.AskSideMax;
            ++count;
        }

        if (count > 0)
        {
            double bidAverage = bidSum / count;
            double askAverage = askSum / count;
            _recentBidAskScaleBaseline = Math.Max(RecentBidAskBaselineMin,
                Math.Max(bidAverage, askAverage));
        }

        return _recentBidAskScaleBaseline;
    }

    private double RecentBidAskScaleMax()
    {
        return Math.Max(RecentBidAskBaselineMin,
            _recentBidAskScaleBaseline * RecentBidAskFullWidthMultiplier);
    }

    private double CurrentRunningDeltaAbsMax()
    {
        double maxAbs = 0.0;
        foreach (double value in _runningDeltaByTick.Values)
            maxAbs = Math.Max(maxAbs, Math.Abs(value));
        return maxAbs;
    }

    private bool TryGetRunningDeltaSummary(out string text,
        out double netDelta)
    {
        double totalVolume = _runningDeltaBuyVolume + _runningDeltaSellVolume;
        netDelta = _runningDeltaBuyVolume - _runningDeltaSellVolume;
        if (totalVolume < 0.5 || Math.Abs(netDelta) < 0.5)
        {
            text = "";
            return false;
        }

        double pct = netDelta / totalVolume * 100.0;
        text = string.Format(CultureInfo.InvariantCulture,
            "{0:0;-0}\n{1:0.0}%", netDelta, pct);
        return true;
    }

    private void ApplyRunningDeltaSummaryToStagedRows(int firstVisibleRow,
        int lastVisibleRow, double deltaColumnWidth)
    {
        if (!TryGetRunningDeltaSummary(out string text, out double netDelta)
            || _ladderRows <= 0)
        {
            return;
        }

        int row = netDelta >= 0.0 ? lastVisibleRow : firstVisibleRow;
        row = Math.Clamp(row, 0, _ladderRows - 1);
        ref RowRenderState s = ref _stagedRows[row];
        s.DeltaText = text;
        s.DeltaFg = Brushes.White;
        s.DeltaCellBg = BrushFor(netDelta >= 0.0 ? "#052A15" : "#36070A");
        s.DeltaBarBg = Brushes.Transparent;
        s.DeltaBarMargin = new Thickness(Math.Max(1.0, deltaColumnWidth),
            0, 0, 0);
        s.DeltaFs = 9.0;
        s.DeltaLineHeight = 8.5;
    }

    private void RefreshDepth()
    {
        long start = Stopwatch.GetTimestamp();
        try
        {
            RefreshDepthCore();
        }
        finally
        {
            long elapsed = Stopwatch.GetTimestamp() - start;
            _renderMetrics.RecordFrame(start, elapsed);
            UpdateDepthPerfText();
        }
    }

    private void UpdateDepthPerfText()
    {
        long nowMs = Environment.TickCount64;
        if (nowMs - _lastPerfTextUpdateMs < 250)
            return;

        _lastPerfTextUpdateMs = nowMs;
        string age = _lastBookAgeMs >= 0
            ? $" Age {_lastBookAgeMs}ms" : "";
        DepthPerfText.Text = _renderMetrics.Format() + age;
    }

    private void SetDepthHeaderSymbol(string? symbol = null)
    {
        string text = !string.IsNullOrWhiteSpace(symbol)
            ? symbol.Trim()
            : _lastBookSymbol;
        if (string.IsNullOrWhiteSpace(text))
            text = IsLiteFollowerMode ? $"{_windowDisplayName} waiting"
                : "NQM6.CME";

        DepthStatusText.Text = text;
        if (IsLiteFollowerMode)
            Title = $"{_windowDisplayName} - {text} [{AppBuild}]";
    }

    private void RefreshDepthCore()
    {
        if (_mockMarketMode)
        {
            PaintMockMarketDepth();
            return;
        }

        OpenBookMemoryIfNeeded();
        if (_bookAccessor == null)
        {
            _lastBookAgeMs = -1;
            if (!IsLiteFollowerMode
                && PaintMergePreviewDepthFallback("waiting for Sierra"))
            {
                return;
            }

            if (ShowMockDepthWhenStale)
                PaintMockDepth("mock - waiting");
            else
            {
                SetDepthHeaderSymbol();
                ClearDepthRows();
            }
            return;
        }

        uint seq1 = _bookAccessor.ReadUInt32(4);
        if ((seq1 & 1u) != 0)
            return;

        int layout = _bookAccessor.ReadInt32(0);
        int enabled = _bookAccessor.ReadInt32(8);
        long updateMs = _bookAccessor.ReadInt64(24);
        string symbol = ReadAscii(_bookAccessor, 32, 32);
        double tickSize = _bookAccessor.ReadDouble(64);
        double lastPrice = _bookAccessor.ReadDouble(72);
        if (tickSize <= 0.0)
            tickSize = 0.25;
        double bid = _bookAccessor.ReadDouble(80);
        double ask = _bookAccessor.ReadDouble(88);
        int bidLevels = _bookAccessor.ReadInt32(96);
        int askLevels = _bookAccessor.ReadInt32(100);
        double positionAvgPrice = 0.0;
        int positionQty = 0;
        double lastFillPrice = 0.0;
        int lastFillSide = 0;
        if (_bookMappedLayoutVersion >= 4)
        {
            positionAvgPrice = _bookAccessor.ReadDouble(104);
            positionQty = _bookAccessor.ReadInt32(112);
            int lastFillTick = _bookAccessor.ReadInt32(116);
            lastFillSide = _bookAccessor.ReadInt32(120);
            if (!double.IsFinite(positionAvgPrice)
                || positionAvgPrice <= 0.0
                || Math.Abs(positionQty) > 10000)
            {
                positionAvgPrice = 0.0;
                positionQty = 0;
            }
            if ((lastFillSide == 1 || lastFillSide == -1)
                && lastFillTick > 0)
            {
                lastFillPrice = lastFillTick * tickSize;
            }
            else
            {
                lastFillSide = 0;
            }
        }
        if (positionQty == 0)
        {
            positionAvgPrice = 0.0;
            lastFillPrice = 0.0;
            lastFillSide = 0;
        }

        uint seq2 = _bookAccessor.ReadUInt32(4);
        if (seq1 != seq2 || (seq2 & 1u) != 0)
            return;

        long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - updateMs;
        _lastBookAgeMs = ageMs;
        if (layout != _bookMappedLayoutVersion || enabled == 0 || ageMs > 2500)
        {
            CloseBookMemory();
            _lastBookAgeMs = -1;
            ResetDepthStacking();
            if (!IsLiteFollowerMode && PaintMergePreviewDepthFallback("stale"))
                return;

            if (ShowMockDepthWhenStale)
                PaintMockDepth("mock - stale");
            else
            {
                SetDepthHeaderSymbol();
                ClearDepthRows();
            }
            return;
        }

        if (!IsExpectedLiteBookSymbol(symbol))
        {
            CloseBookMemory();
            _lastBookAgeMs = -1;
            ResetDepthStacking();
            _lastBookSymbol = "";
            _lastBookBid = 0.0;
            _lastBookAsk = 0.0;
            SetDepthHeaderSymbol($"{_windowDisplayName} waiting for "
                + $"{SanitizeMappingSuffix(_marketDataChannelSuffix)}");
            ClearDepthRows();
            return;
        }

        ClearReusableDepthMaps();
        Dictionary<long, double> bidByTick = _depthBidByTick;
        Dictionary<long, double> askByTick = _depthAskByTick;
        Dictionary<long, double> recentBidByTick = _depthRecentBidByTick;
        Dictionary<long, double> recentAskByTick = _depthRecentAskByTick;
        int previousPositionQty = _positionQty;
        _lastBookSymbol = symbol;
        SetDepthHeaderSymbol(symbol);
        _lastBookBid = bid;
        _lastBookAsk = ask;
        _lastBookTickSize = tickSize;
        _positionAvgPrice = 0.0;
        _positionQty = 0;
        _lastFillPrice = 0.0;
        _lastFillSide = 0;
        _lastFillPrice = 0.0;
        _lastFillSide = 0;
        _positionAvgPrice = positionAvgPrice;
        _positionQty = positionQty;
        _lastFillPrice = lastFillPrice;
        _lastFillSide = lastFillSide;
        double markPrice = ResolveTradeJournalMarkPrice(lastPrice, bid, ask,
            positionAvgPrice);
        UpdateTradeJournal(symbol, positionQty, positionAvgPrice, markPrice);
        if (previousPositionQty != 0 && _positionQty == 0)
            ResetAfterFlatPosition();

        for (int i = 0; i < _bookMappedLevelCount; ++i)
        {
            long offset = BookHeaderSize + i * _bookMappedLevelSize;
            if (_bookMappedLayoutVersion >= 4)
            {
                double price = _bookAccessor.ReadDouble(offset + 0);
                double bidQty = _bookAccessor.ReadDouble(offset + 8);
                double askQty = _bookAccessor.ReadDouble(offset + 16);
                double recentBidQty = _bookAccessor.ReadDouble(offset + 24);
                double recentAskQty = _bookAccessor.ReadDouble(offset + 32);
                List<double>? bidMboOrders = null;
                List<double>? askMboOrders = null;
                double bidMboQty = 0.0;
                double askMboQty = 0.0;
                if (_bookMappedLayoutVersion >= 6
                    && _bookMappedLevelSize >= BookLevelSize)
                {
                    bidMboOrders = ReadMboOrders(offset + 40);
                    askMboOrders = ReadMboOrders(offset + 40
                        + MboTagsPerSide * 8);
                    bidMboQty = bidMboOrders.Count > 0
                        ? bidMboOrders[0] : 0.0;
                    askMboQty = askMboOrders.Count > 0
                        ? askMboOrders[0] : 0.0;
                }
                else if (_bookMappedLayoutVersion >= 5
                    && _bookMappedLevelSize >= BookV5LevelSize)
                {
                    bidMboQty = _bookAccessor.ReadDouble(offset + 40);
                    askMboQty = _bookAccessor.ReadDouble(offset + 48);
                }
                if (price <= 0.0)
                    continue;

                long tick = PriceToTick(price, tickSize);
                if (bidQty > 0.0)
                    bidByTick[tick] = bidQty;
                if (askQty > 0.0)
                    askByTick[tick] = askQty;
                if (recentBidQty > 0.0)
                    recentBidByTick[tick] = recentBidQty;
                if (recentAskQty > 0.0)
                    recentAskByTick[tick] = recentAskQty;
                if (bidMboQty > 0.0)
                    _depthBidMboByTick[tick] = bidMboQty;
                if (askMboQty > 0.0)
                    _depthAskMboByTick[tick] = askMboQty;
                if (bidMboOrders != null && bidMboOrders.Count > 0)
                    _depthBidMboOrdersByTick[tick] = bidMboOrders;
                else if (bidMboQty > 0.0)
                    _depthBidMboOrdersByTick[tick] =
                        new List<double> { bidMboQty };
                if (askMboOrders != null && askMboOrders.Count > 0)
                    _depthAskMboOrdersByTick[tick] = askMboOrders;
                else if (askMboQty > 0.0)
                    _depthAskMboOrdersByTick[tick] =
                        new List<double> { askMboQty };
            }
            else
            {
                double bidPrice = _bookAccessor.ReadDouble(offset + 0);
                double bidQty = _bookAccessor.ReadDouble(offset + 8);
                double askPrice = _bookAccessor.ReadDouble(offset + 16);
                double askQty = _bookAccessor.ReadDouble(offset + 24);
                double recentBidQty = _bookMappedLevelSize >= 48
                    ? _bookAccessor.ReadDouble(offset + 32) : 0.0;
                double recentAskQty = _bookMappedLevelSize >= 48
                    ? _bookAccessor.ReadDouble(offset + 40) : 0.0;

                if (i < bidLevels && bidPrice > 0.0 && bidQty > 0.0)
                    bidByTick[PriceToTick(bidPrice, tickSize)] = bidQty;
                if (i < askLevels && askPrice > 0.0 && askQty > 0.0)
                    askByTick[PriceToTick(askPrice, tickSize)] = askQty;
                if (i < bidLevels && bidPrice > 0.0 && recentBidQty > 0.0)
                    recentBidByTick[PriceToTick(bidPrice, tickSize)] =
                        recentBidQty;
                if (i < askLevels && askPrice > 0.0 && recentAskQty > 0.0)
                    recentAskByTick[PriceToTick(askPrice, tickSize)] =
                        recentAskQty;
            }
        }

        double center = lastPrice > 0.0 ? lastPrice
            : (bid > 0.0 && ask > 0.0 ? (bid + ask) * 0.5 : bid);
        ApplyFollowerScaleToCurrentMarket(center);
        if (ShowMockDepthWhenStale && _forceMockRecentTapeOverlay)
        {
            SeedMockRecentAround(center, tickSize);
            MergeMockRecent(recentBidByTick, _mockRecentBidByTick);
            MergeMockRecent(recentAskByTick, _mockRecentAskByTick);
        }
        UpdateDepthStacking(symbol, tickSize, bidByTick, askByTick);

        TapeReadResult tapeRead = ReadTapeSnapshot(tickSize, symbol);
        ReadLabelsSnapshot(tickSize);
        ReadQqqLevelsSnapshot(tickSize);
        List<MarketStatsRow> marketStatsRows = ReadMarketStatsSnapshot(symbol);
        Dictionary<long, TapeBucket> tapeByTick =
            (tapeRead == TapeReadResult.Fresh
                || (tapeRead == TapeReadResult.KeepLast
                    && _tapeByTick.Count > 0))
                ? _tapeByTick
                : BuildTapeBucketsFromRecent(recentBidByTick,
                    recentAskByTick);
        _mergePreviewLadderFallbackActive = false;
        double displayCenter = DisplayLadderCenter(center, tickSize, bid, ask,
            bidByTick, askByTick, recentBidByTick, recentAskByTick,
            tapeByTick);
        PaintPriceLadder(displayCenter, center, tickSize, bid, ask, bidByTick,
            askByTick, recentBidByTick, recentAskByTick, tapeByTick,
            marketStatsRows);
        PublishScaleLinkFromVisibleDom(symbol, tickSize, displayCenter);
        RenderPriceActionPanel(tickSize, bidByTick, askByTick);
    }

    private void RenderPriceActionPanel(double tickSize,
        Dictionary<long, double> bidByTick, Dictionary<long, double> askByTick)
    {
        if (PriceActionCanvas == null || PriceActionStatusText == null)
            return;

        PriceActionCanvas.Children.Clear();
        double width = PriceActionCanvas.ActualWidth > 0.0
            ? PriceActionCanvas.ActualWidth : 290.0;
        double height = PriceActionCanvas.ActualHeight > 0.0
            ? PriceActionCanvas.ActualHeight : 460.0;
        if (width < 80.0 || height < 80.0)
            return;

        if (_ladderPrices.Count == 0 || _ladderRows <= 0)
        {
            PriceActionStatusText.Text = " waiting";
            return;
        }

        double rowHeight = _ladderRowHeight > 0.0
            ? _ladderRowHeight : DefaultLadderRowHeight;
        double scrollOffset = DepthScroll?.VerticalOffset ?? 0.0;
        double RowCenterForPrice(double price)
        {
            if (_ladderPrices.Count == 0 || tickSize <= 0.0)
                return double.NaN;

            double rowPoints = tickSize * Math.Max(1, _activeLadderRowTicks);
            if (rowPoints <= 0.0)
                return double.NaN;

            double topPrice = _ladderPrices[0];
            return ((topPrice - price) / rowPoints) * rowHeight
                + rowHeight * 0.5 - scrollOffset;
        }
        double RowCenterForTick(long tick)
        {
            return RowCenterForPrice(tick * tickSize);
        }

        double visiblePriceHigh = double.NaN;
        double visiblePriceLow = double.NaN;
        if (_ladderPrices.Count > 0 && tickSize > 0.0)
        {
            double rowPoints = tickSize * Math.Max(1, _activeLadderRowTicks);
            if (rowPoints > 0.0 && rowHeight > 0.0)
            {
                double topPrice = _ladderPrices[0];
                double PriceForY(double y)
                {
                    return topPrice - ((y - rowHeight * 0.5 + scrollOffset)
                        / rowHeight) * rowPoints;
                }

                double priceAtTop = PriceForY(0.0);
                double priceAtBottom = PriceForY(height);
                visiblePriceHigh = Math.Max(priceAtTop, priceAtBottom);
                visiblePriceLow = Math.Min(priceAtTop, priceAtBottom);
            }
        }

        MergePreviewSnapshot? mergePreview =
            _priceActionPanelMode == PriceActionPanelMode.MergedBars
                ? TryReadMergePreviewSnapshot() : null;
        if (mergePreview != null)
        {
            ScalpAvgSnapshot? scalpAvg = TryReadScalpAvgSnapshot();
            DrawMergePreviewPanel(mergePreview, width, height,
                RowCenterForPrice, visiblePriceHigh, visiblePriceLow,
                scalpAvg);
            DrawVisibleBidAskHistogram(RowCenterForTick, bidByTick, askByTick,
                width, height, rowHeight);
            return;
        }

        bool hasSierraDisplayBubbles = ReadDisplayBubblesSnapshot();
        if (hasSierraDisplayBubbles)
        {
            DrawSierraDisplayZones(RowCenterForTick, tickSize, width, height);
            DrawSierraDisplayBubbles(RowCenterForTick, tickSize, width, height);
        }
        else
        {
            DrawDomAlignedActivityRectangles(RowCenterForTick, tickSize, width,
                height);
            DrawDomAlignedFibTargets(RowCenterForTick, tickSize, width, height);
            DrawDomAlignedPrintDots(RowCenterForTick, tickSize, width, height);
        }
        DrawVisibleBidAskHistogram(RowCenterForTick, bidByTick, askByTick,
            width, height, rowHeight);
        DrawDomLevelOverlays(_labelsByTick, RowCenterForPrice, 0.0, 0.0,
            width, height, false);
        DrawDomLevelOverlays(_qqqLevelsByTick, RowCenterForPrice, 0.0, 0.0,
            width, height, true);

        if (_positionQty != 0 && _positionAvgPrice > 0.0)
        {
            double y = RowCenterForTick(PriceToTick(_positionAvgPrice, tickSize));
            if (double.IsFinite(y) && y >= 0.0 && y <= height)
            {
                Line avgLine = new()
                {
                    X1 = 0,
                    X2 = width,
                    Y1 = y,
                    Y2 = y,
                    Stroke = BrushFor("#00E5FF"),
                    StrokeThickness = 1.4,
                    Opacity = 0.9
                };
                PriceActionCanvas.Children.Add(avgLine);
            }
        }

        PriceActionStatusText.Text =
            _priceActionPanelMode == PriceActionPanelMode.TimeSales
                ? $" T&S {_lastTapeCount} prints"
                : $" {_lastTapeCount} prints";
    }

    private MergePreviewSnapshot? TryReadMergePreviewSnapshot()
    {
        _lastMergePreviewReadStatus = "";
        string mergePreviewPath = MergePreviewPathForMode();
        FileInfo mergeFile = new(mergePreviewPath);
        if (!mergeFile.Exists)
        {
            _lastMergePreviewReadStatus = "merge file missing";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }

        string[] lines;
        try
        {
            using FileStream stream = new(mergePreviewPath, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new(stream);
            List<string> loadedLines = new();
            while (!reader.EndOfStream)
                loadedLines.Add(reader.ReadLine() ?? "");
            lines = loadedLines.ToArray();
        }
        catch (IOException)
        {
            _lastMergePreviewReadStatus = "merge file locked";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            _lastMergePreviewReadStatus = "merge file denied";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }

        if (lines.Length == 0)
        {
            _lastMergePreviewReadStatus = "merge file empty";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }

        string[] header = lines[0].Split('|');
        if (header.Length < 9 || header[0] != "H")
        {
            _lastMergePreviewReadStatus = "merge header invalid";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }
        if (!IsAcceptedMergePreviewBuild(header[1]))
        {
            _lastMergePreviewReadStatus = $"merge build {header[1]} rejected";
            LogMergePreviewRead(_lastMergePreviewReadStatus, null);
            return null;
        }

        MergePreviewSnapshot snapshot = new()
        {
            Build = header[1],
            Symbol = header[2],
            BarSeconds = ParseIntInvariant(header[3]),
            StartHHMM = ParseIntInvariant(header[4]),
            BoundaryIndex = ParseIntInvariant(header[7]),
            CurrentTime = header[8],
            SourcePath = mergePreviewPath,
            FileLength = mergeFile.Length,
            FileLastWriteUtc = mergeFile.LastWriteTimeUtc,
            HeaderLine = lines[0]
        };

        for (int i = 1; i < lines.Length; ++i)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] parts = line.Split('|');
            char type = parts[0].Length > 0 ? parts[0][0] : '\0';
            if (type == 'D')
            {
                snapshot.DiagnosticLine = line;
                continue;
            }
            if (parts.Length < 12)
                continue;

            MergePreviewBar bar = new(
                ParseIntInvariant(parts[1]),
                ParseLongInvariant(parts[2]),
                ParseDoubleInvariant(parts[3]),
                ParseDoubleInvariant(parts[4]),
                ParseDoubleInvariant(parts[5]),
                ParseDoubleInvariant(parts[6]),
                ParseIntInvariant(parts[7]),
                ParseIntInvariant(parts[8]),
                ParseIntInvariant(parts[9]),
                ParseIntInvariant(parts[10]),
                ParseIntInvariant(parts[11]),
                parts.Length > 12 ? ParseDoubleInvariant(parts[12]) : 0.0,
                parts.Length > 13 ? ParseDoubleInvariant(parts[13]) : 0.0,
                parts.Length > 14 ? ParseDoubleInvariant(parts[14]) : 0.0,
                parts.Length > 15 ? ParseDoubleInvariant(parts[15]) : 0.0,
                parts.Length > 16 ? ParseDoubleInvariant(parts[16]) : 0.0);

            if (bar.High <= 0.0 && bar.Low <= 0.0)
                continue;

            if (type == 'R')
            {
                if (snapshot.FirstRawLine.Length == 0)
                    snapshot.FirstRawLine = line;
                snapshot.LastRawLine = line;
                snapshot.Raw.Add(bar);
            }
            else if (type == 'M')
            {
                if (snapshot.FirstMergedLine.Length == 0)
                    snapshot.FirstMergedLine = line;
                snapshot.LastMergedLine = line;
                snapshot.Merged.Add(bar);
            }
        }

        if (snapshot.Raw.Count > 0 || snapshot.Merged.Count > 0)
        {
            LogMergePreviewRead("merge ok", snapshot);
            return snapshot;
        }

        _lastMergePreviewReadStatus = "merge file has no bars";
        LogMergePreviewRead(_lastMergePreviewReadStatus, null);
        return null;
    }

    private void LogMergePreviewRead(string status,
        MergePreviewSnapshot? snapshot)
    {
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string key = snapshot == null
            ? status
            : $"{status}|{snapshot.Build}|{snapshot.Raw.Count}|"
                + $"{snapshot.Merged.Count}|{snapshot.CurrentTime}|"
                + $"{snapshot.FileLength}|{snapshot.FileLastWriteUtc.Ticks}";
        if (string.Equals(key, _lastMergePreviewLogKey,
                StringComparison.Ordinal)
            && nowMs - _lastMergePreviewLogUnixMs < 1000)
        {
            return;
        }

        _lastMergePreviewLogKey = key;
        _lastMergePreviewLogUnixMs = nowMs;
        string detail = snapshot == null
            ? ""
            : $"build={snapshot.Build}|symbol={snapshot.Symbol}|"
                + $"raw={snapshot.Raw.Count}|merged={snapshot.Merged.Count}|"
                + $"time={snapshot.CurrentTime}|"
                + $"path={snapshot.SourcePath}|bytes={snapshot.FileLength}|"
                + $"fileWriteUtc={snapshot.FileLastWriteUtc:O}|"
                + $"header={snapshot.HeaderLine}|"
                + $"diag={snapshot.DiagnosticLine}|"
                + $"firstRaw={snapshot.FirstRawLine}|"
                + $"lastRaw={snapshot.LastRawLine}|"
                + $"firstMerged={snapshot.FirstMergedLine}|"
                + $"lastMerged={snapshot.LastMergedLine}";
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.AppendAllText(MergePreviewReadLogPath,
                $"{nowMs}|{status}|{detail}{Environment.NewLine}");
        }
        catch
        {
            // Diagnostics must never interfere with trading UI rendering.
        }
        WriteCombinedHandoffLog("read", $"{nowMs}|{status}|{detail}",
            snapshot);
    }

    private void LogMergePreviewRender(MergePreviewSnapshot snapshot,
        double width, double height, bool ladderAligned, double chartTop,
        double chartHeight, double chartWidth, int rawDrawCount,
        int overlayDrawCount, MergePreviewBar? lastBar,
        double visiblePriceHigh, double visiblePriceLow,
        double mappedHighY, double mappedLowY, double mappedOpenY,
        double mappedCloseY, bool isInsideViewport, bool isClippedAbove,
        bool isClippedBelow)
    {
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string key = $"{snapshot.Build}|{snapshot.Raw.Count}|"
            + $"{snapshot.Merged.Count}|{snapshot.CurrentTime}|"
            + $"{snapshot.FileLength}|{snapshot.FileLastWriteUtc.Ticks}|"
            + $"{width:0}|{height:0}|{ladderAligned}|"
            + $"{rawDrawCount}|{overlayDrawCount}";
        if (string.Equals(key, _lastMergePreviewRenderLogKey,
                StringComparison.Ordinal)
            && nowMs - _lastMergePreviewRenderLogUnixMs < 1000)
        {
            return;
        }

        _lastMergePreviewRenderLogKey = key;
        _lastMergePreviewRenderLogUnixMs = nowMs;
        string last = lastBar.HasValue
            ? FormatMergePreviewBar(lastBar.Value)
            : "none";
        string detail =
            $"build={AppBuild}|sourceBuild={snapshot.Build}|"
            + $"symbol={snapshot.Symbol}|raw={snapshot.Raw.Count}|"
            + $"merged={snapshot.Merged.Count}|rawDraw={rawDrawCount}|"
            + $"overlayDraw={overlayDrawCount}|"
            + $"time={snapshot.CurrentTime}|ladderAligned={ladderAligned}|"
            + $"panelLeft=0.0|panelTop=0.0|"
            + $"panelWidth={width:0.0}|panelHeight={height:0.0}|"
            + $"panel={width:0.0}x{height:0.0}|"
            + $"chartTop={chartTop:0.0}|chartHeight={chartHeight:0.0}|"
            + $"chartWidth={chartWidth:0.0}|"
            + $"visiblePriceHigh={FormatDiagnosticDouble(visiblePriceHigh)}|"
            + $"visiblePriceLow={FormatDiagnosticDouble(visiblePriceLow)}|"
            + $"mappedHighY={FormatDiagnosticDouble(mappedHighY)}|"
            + $"mappedLowY={FormatDiagnosticDouble(mappedLowY)}|"
            + $"mappedOpenY={FormatDiagnosticDouble(mappedOpenY)}|"
            + $"mappedCloseY={FormatDiagnosticDouble(mappedCloseY)}|"
            + $"isInsideViewport={isInsideViewport}|"
            + $"isClippedAbove={isClippedAbove}|"
            + $"isClippedBelow={isClippedBelow}|"
            + $"bytes={snapshot.FileLength}|"
            + $"fileWriteUtc={snapshot.FileLastWriteUtc:O}|"
            + $"diag={snapshot.DiagnosticLine}|lastDrawn={last}|"
            + $"firstRaw={snapshot.FirstRawLine}|"
            + $"lastRaw={snapshot.LastRawLine}|"
            + $"firstMerged={snapshot.FirstMergedLine}|"
            + $"lastMerged={snapshot.LastMergedLine}";
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.AppendAllText(MergePreviewRenderLogPath,
                $"{nowMs}|render|{detail}{Environment.NewLine}");
        }
        catch
        {
            // Render diagnostics must never interfere with the DOM.
        }
        WriteCombinedHandoffLog("render", $"{nowMs}|render|{detail}",
            snapshot);
    }

    private void WriteCombinedHandoffLog(string phase, string domLine,
        MergePreviewSnapshot? snapshot)
    {
        try
        {
            string? directory =
                System.IO.Path.GetDirectoryName(CombinedHandoffLogPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            System.Text.StringBuilder text = new();
            text.AppendLine("CHRIS DOM / SIERRA HANDOFF CURRENT");
            text.AppendLine($"utc={DateTime.UtcNow:O}");
            text.AppendLine($"local={DateTime.Now:O}");
            text.AppendLine($"phase={phase}");
            text.AppendLine();
            text.AppendLine("[PATHS]");
            text.AppendLine($"mergePreview={snapshot?.SourcePath ?? MergePreviewPathForMode()}");
            text.AppendLine($"sierraShowState={SierraShowStatePath}");
            text.AppendLine($"domReadLog={MergePreviewReadLogPath}");
            text.AppendLine($"domRenderLog={MergePreviewRenderLogPath}");
            text.AppendLine();
            text.AppendLine("[DOM]");
            text.AppendLine($"appBuild={AppBuild}");
            text.AppendLine(domLine);
            text.AppendLine();
            text.AppendLine("[MERGE_PREVIEW_SNAPSHOT]");
            if (snapshot == null)
            {
                text.AppendLine("snapshot=null");
            }
            else
            {
                text.AppendLine($"sourceBuild={snapshot.Build}");
                text.AppendLine($"symbol={snapshot.Symbol}");
                text.AppendLine($"rawCount={snapshot.Raw.Count}");
                text.AppendLine($"mergedCount={snapshot.Merged.Count}");
                text.AppendLine($"currentTime={snapshot.CurrentTime}");
                text.AppendLine($"fileLength={snapshot.FileLength}");
                text.AppendLine($"fileLastWriteUtc={snapshot.FileLastWriteUtc:O}");
                text.AppendLine($"header={snapshot.HeaderLine}");
                text.AppendLine($"diagnostic={snapshot.DiagnosticLine}");
                text.AppendLine($"firstRaw={snapshot.FirstRawLine}");
                text.AppendLine($"lastRaw={snapshot.LastRawLine}");
                text.AppendLine($"firstMerged={snapshot.FirstMergedLine}");
                text.AppendLine($"lastMerged={snapshot.LastMergedLine}");
            }

            text.AppendLine();
            text.AppendLine("[SIERRA show_state_current.txt]");
            if (File.Exists(SierraShowStatePath))
                text.Append(File.ReadAllText(SierraShowStatePath));
            else
                text.AppendLine("missing");

            File.WriteAllText(CombinedHandoffLogPath, text.ToString());
        }
        catch
        {
            // Combined diagnostics are best-effort only.
        }
    }

    private static string FormatMergePreviewBar(MergePreviewBar bar)
    {
        return $"idx={bar.Index},ms={bar.DateTimeMs},"
            + $"O={bar.Open:0.00},H={bar.High:0.00},"
            + $"L={bar.Low:0.00},C={bar.Close:0.00},"
            + $"src={bar.FirstSource}-{bar.LastSource},"
            + $"bars={bar.SourceBars},vol={bar.Volume:0},"
            + $"poc={bar.PocPrice:0.00}/{bar.PocVolume:0},"
            + $"pause={bar.PauseBars},"
            + $"merge={bar.MergeMark}";
    }

    private static string FormatDiagnosticDouble(double value)
    {
        return double.IsFinite(value)
            ? value.ToString("0.00", CultureInfo.InvariantCulture)
            : "nan";
    }

    private static bool IsAcceptedMergePreviewBuild(string build)
    {
        return string.Equals(build, "BUILD_023_ACTIVE_BAR_PREVIEW",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_024_DOM_RIGHT_EDGE_FOLLOW",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_028_THROUGH_HHMM_CONTROL",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_029_SHOW_BAR_STEP",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_030_SHOW_STEP_MERGES",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_031_ACTIVE_SHOW_THROUGH",
                StringComparison.Ordinal)
            || string.Equals(build, "BUILD_032_HOLD_SHOW_THROUGH",
                StringComparison.Ordinal);
    }

    private void RenderMergePreviewOverlayIfAvailable()
    {
        if (PriceActionCanvas == null || PriceActionStatusText == null)
            return;

        MergePreviewSnapshot? mergePreview = TryReadMergePreviewSnapshot();
        if (mergePreview == null)
            return;

        double width = PriceActionCanvas.ActualWidth > 0.0
            ? PriceActionCanvas.ActualWidth : 290.0;
        double height = PriceActionCanvas.ActualHeight > 0.0
            ? PriceActionCanvas.ActualHeight : 460.0;
        if (width < 80.0 || height < 80.0)
        {
            PriceActionStatusText.Text = " merge preview sizing";
            return;
        }

        PriceActionCanvas.Children.Clear();
        DrawMergePreviewPanel(mergePreview, width, height);
    }

    private void EnsureMergePreviewVisibleFallback()
    {
        if (PriceActionCanvas == null || PriceActionStatusText == null)
            return;
        if (PriceActionCanvas.Children.Count > 0)
            return;

        MergePreviewSnapshot? mergePreview = TryReadMergePreviewSnapshot();
        if (mergePreview == null)
        {
            if (!string.IsNullOrWhiteSpace(_lastMergePreviewReadStatus))
                PriceActionStatusText.Text = $" {_lastMergePreviewReadStatus}";
            return;
        }

        double width = PriceActionCanvas.ActualWidth > 0.0
            ? PriceActionCanvas.ActualWidth : 290.0;
        double height = PriceActionCanvas.ActualHeight > 0.0
            ? PriceActionCanvas.ActualHeight : 460.0;
        if (width < 80.0 || height < 80.0)
        {
            PriceActionStatusText.Text = " merge preview sizing";
            return;
        }

        PriceActionCanvas.Children.Clear();
        DrawMergePreviewPanel(mergePreview, width, height);
    }

    private static int ParseIntInvariant(string text)
    {
        return int.TryParse(text, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int value) ? value : 0;
    }

    private static long ParseLongInvariant(string text)
    {
        return long.TryParse(text, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out long value) ? value : 0L;
    }

    private static double ParseDoubleInvariant(string text)
    {
        return double.TryParse(text, NumberStyles.Float,
            CultureInfo.InvariantCulture, out double value) ? value : 0.0;
    }

    private static string MergeDiagnosticValue(string diagnosticLine,
        string key)
    {
        if (string.IsNullOrWhiteSpace(diagnosticLine))
            return "";

        string[] parts = diagnosticLine.Split('|');
        for (int i = 1; i + 1 < parts.Length; ++i)
        {
            if (string.Equals(parts[i], key, StringComparison.Ordinal))
                return parts[i + 1];
        }
        return "";
    }

    private static string MergeDiagnosticSummary(MergePreviewSnapshot snapshot)
    {
        string source = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "throughSource");
        string startIdx = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "startIdx");
        string throughIdx = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "throughIdx");
        string rawStart = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "rawStart");
        string activeOut = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "activeOut");
        string rawCount = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "rawCount");
        string mergedCount = MergeDiagnosticValue(snapshot.DiagnosticLine,
            "mergedCount");

        return $"src {source} raw {rawCount} merged {mergedCount}"
            + $" start {startIdx} thru {throughIdx}"
            + $" rawStart {rawStart} active {activeOut}";
    }

    private void DrawMergePreviewPanel(MergePreviewSnapshot snapshot,
        double width, double height, Func<double, double>? yForPrice = null,
        double visiblePriceHigh = double.NaN,
        double visiblePriceLow = double.NaN,
        ScalpAvgSnapshot? scalpAvg = null)
    {
        PriceActionStatusText.Text = "";

        double pad = 8.0;
        bool ladderAligned = yForPrice != null;
        double headerHeight = 0.0;
        double rightReserve = ladderAligned
            ? PriceActionLiquidityStripWidth + PriceActionLiquidityGap
            : 0.0;
        double chartWidth = Math.Max(80.0, width - pad * 2.0
            - rightReserve);
        double chartTop = pad + headerHeight;
        double chartHeight = Math.Max(80.0, height - chartTop - pad);

        List<MergePreviewBar> summaryBars = snapshot.Merged.Count > 0
            ? snapshot.Merged : snapshot.Raw;
        MergePreviewBar? lastBar = summaryBars.Count > 0
            ? summaryBars[^1] : null;
        bool drawRawContext = ShowRawMergePreviewContext ||
            snapshot.Merged.Count == 0;
        int rawDrawCount = drawRawContext
            ? Math.Min(snapshot.Raw.Count, 32)
            : 0;
        int overlayDrawCount = Math.Min(summaryBars.Count, 32);
        double mappedHighY = double.NaN;
        double mappedLowY = double.NaN;
        double mappedOpenY = double.NaN;
        double mappedCloseY = double.NaN;
        bool isInsideViewport = false;
        bool isClippedAbove = false;
        bool isClippedBelow = false;
        if (lastBar.HasValue && yForPrice != null)
        {
            MergePreviewBar bar = lastBar.Value;
            mappedHighY = yForPrice(bar.High);
            mappedLowY = yForPrice(bar.Low);
            mappedOpenY = yForPrice(bar.Open);
            mappedCloseY = yForPrice(bar.Close);
            double minY = Math.Min(Math.Min(mappedHighY, mappedLowY),
                Math.Min(mappedOpenY, mappedCloseY));
            double maxY = Math.Max(Math.Max(mappedHighY, mappedLowY),
                Math.Max(mappedOpenY, mappedCloseY));
            if (double.IsFinite(minY) && double.IsFinite(maxY))
            {
                isInsideViewport = maxY >= 0.0 && minY <= height;
                isClippedAbove = minY < 0.0;
                isClippedBelow = maxY > height;
            }
        }
        LogMergePreviewRender(snapshot, width, height, ladderAligned, chartTop,
            chartHeight, chartWidth, rawDrawCount, overlayDrawCount, lastBar,
            visiblePriceHigh, visiblePriceLow, mappedHighY, mappedLowY,
            mappedOpenY, mappedCloseY, isInsideViewport, isClippedAbove,
            isClippedBelow);

        Func<double, double>? chartMapper = ladderAligned ? yForPrice : null;
        if (drawRawContext)
        {
            DrawPreviewChart(snapshot.Raw, pad, chartTop, chartWidth,
                chartHeight, true, chartMapper);
        }
        DrawPreviewChart(snapshot.Merged.Count > 0
                ? snapshot.Merged : snapshot.Raw,
            pad, chartTop, chartWidth, chartHeight, false, chartMapper);
        if (chartMapper != null)
        {
            DrawDomLevelOverlays(_labelsByTick, chartMapper, pad, chartTop,
                chartWidth, chartHeight, false);
            DrawDomLevelOverlays(_qqqLevelsByTick, chartMapper, pad, chartTop,
                chartWidth, chartHeight, true);
            DrawScalpAverageOverlay(scalpAvg, summaryBars, chartMapper, pad,
                chartTop, chartWidth, chartHeight);
        }

        if (EnableMergePreviewVisualDebug)
            DrawMergePreviewDebugOverlay(pad, chartTop, chartWidth,
                chartHeight);
    }

    private void DrawDomLevelOverlays(
        Dictionary<long, List<DomLevelLabel>> levelsByTick,
        Func<double, double> yForPrice, double left, double top, double width,
        double height, bool qqq)
    {
        if (levelsByTick.Count == 0)
            return;

        double bottom = top + height;
        foreach (List<DomLevelLabel> levels in levelsByTick.Values)
        {
            foreach (DomLevelLabel level in levels)
            {
                double y = yForPrice(level.Price);
                if (!double.IsFinite(y) || y < top - 2.0 || y > bottom + 2.0)
                    continue;

                DrawDomLevelOverlay(level, y, left, width, qqq);
            }
        }
    }

    private bool ShouldDrawEsPointSeparators()
    {
        if (!IsLiteFollowerMode)
            return false;

        return string.IsNullOrWhiteSpace(_lastBookSymbol)
            || SymbolsLikelyMatch("ES", _lastBookSymbol);
    }

    private void DrawDomLevelOverlay(DomLevelLabel level, double y,
        double left, double width, bool qqq)
    {
        string text = DomLevelDisplayText(level.Text, qqq);
        SolidColorBrush brush = DomLevelBrush(level, qqq);
        double thickness = LabelLineThickness(level.Text, qqq);
        DoubleCollection? dash = LabelLineDash(level.Text, qqq);

        Line line = new()
        {
            X1 = left,
            X2 = left + width,
            Y1 = y,
            Y2 = y,
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeDashArray = dash,
            Opacity = qqq ? 0.58 : 0.78,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(line, 19);
        PriceActionCanvas.Children.Add(line);

        double labelFontSize = qqq ? 11.5 : 12.5;
        double labelWidth = Math.Clamp(text.Length * (qqq ? 8.5 : 9.8)
            + 22.0, qqq ? 74.0 : 84.0, qqq ? 150.0 : 170.0);
        double labelHeight = qqq ? 21.0 : 22.0;
        Border tag = new()
        {
            Width = labelWidth,
            Height = labelHeight,
            Background = BrushFor("#020304"),
            BorderBrush = brush,
            BorderThickness = new Thickness(qqq ? 0.6 : 0.8),
            CornerRadius = new CornerRadius(1),
            Child = new TextBlock
            {
                Text = text,
                Foreground = brush,
                FontSize = labelFontSize,
                FontWeight = FontWeights.Black,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            },
            Opacity = 0.96,
            IsHitTestVisible = false
        };

        Canvas.SetLeft(tag, left + Math.Max(4.0, (width - labelWidth) * 0.5));
        Canvas.SetTop(tag, y - labelHeight * 0.5);
        Panel.SetZIndex(tag, 44);
        PriceActionCanvas.Children.Add(tag);
    }

    private static double LabelLineThickness(string label, bool qqq)
    {
        if (qqq)
            return 3.0;

        string text = DomLevelDisplayText(label, qqq: false);
        return text.StartsWith("w", StringComparison.OrdinalIgnoreCase)
            ? 5.0 : 1.5;
    }

    private static string FormatQqqLevelText(string text)
    {
        string first = text.Split(new[] { ' ', '\t', '|', ',' },
            StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? text;
        return double.TryParse(first, NumberStyles.Float,
                CultureInfo.InvariantCulture, out double value)
            ? value.ToString("0.00", CultureInfo.InvariantCulture)
            : first;
    }

    private static DoubleCollection? LabelLineDash(string label, bool qqq)
    {
        if (qqq)
            return null;

        string text = DomLevelDisplayText(label, qqq: false);
        if (text is "preHI" or "preLO")
            return new DoubleCollection { 1.5, 3.0 };
        if (text.StartsWith("preVAL", StringComparison.Ordinal)
            || text == "prePOC")
        {
            return new DoubleCollection { 5.0, 3.0 };
        }
        return null;
    }

    private static string DomLevelDisplayText(string text, bool qqq)
    {
        if (qqq)
            return FormatQqqLevelText(text);

        return NormalizeDomLevelKey(text) switch
        {
            "PDH" => "HIGH",
            "PDL" => "LOW",
            "PDC" => "CLOSE",
            "PD VAH" or "PDVAH" => "Val HI",
            "PD POC" or "PDPOC" => "POC",
            "PD VAL" or "PDVAL" => "Val LO",
            "ONH" or "PMH" => "preHI",
            "ONL" or "PML" => "preLO",
            "ON VAH" or "ONVAH" or "PM VAH" or "PMVAH" => "preVALHi",
            "ON POC" or "ONPOC" or "PM POC" or "PMPOC" => "prePOC",
            "ON VAL" or "ONVAL" or "PM VAL" or "PMVAL" => "preVALLo",
            "PW VAH" or "PWVAH" or "PWAH" or "PW VALUE HIGH" => "wValue HI",
            "PW POC" or "PWPOC" or "PW VALUE POC" => "wValue POC",
            "PW VAL" or "PWVAL" or "PWAL" or "PW VALUE LOW" => "wValue LO",
            "PWH" => "wHIGH",
            "PWL" => "wLOW",
            "PWC" => "wCLOSE",
            _ => text.Trim()
        };
    }

    private static SolidColorBrush DomLevelBrush(DomLevelLabel level, bool qqq)
    {
        int colorRef = DomLevelColorRef(level, qqq);
        return BrushForColorRef(colorRef, qqq ? "#77E7FF" : "#FFD45A");
    }

    private static int DomLevelColorRef(DomLevelLabel level, bool qqq)
    {
        if (qqq)
            return level.ColorRgb != 0 ? level.ColorRgb : ColorRef(0, 190, 255);

        return DomLevelDisplayText(level.Text, qqq: false) switch
        {
            "HIGH" => ColorRef(0, 255, 0),
            "LOW" => ColorRef(255, 0, 0),
            "CLOSE" => ColorRef(255, 128, 0),
            "Val HI" => ColorRef(0, 175, 0),
            "POC" => ColorRef(255, 255, 0),
            "Val LO" => ColorRef(175, 0, 0),
            "preHI" => ColorRef(0, 128, 0),
            "preLO" => ColorRef(128, 0, 0),
            "preVALHi" => ColorRef(0, 150, 0),
            "prePOC" => ColorRef(255, 255, 0),
            "preVALLo" => ColorRef(150, 0, 0),
            "wValue HI" => ColorRef(0, 255, 0),
            "wValue POC" => ColorRef(255, 255, 0),
            "wValue LO" => ColorRef(255, 0, 0),
            "wHIGH" => ColorRef(0, 255, 0),
            "wLOW" => ColorRef(255, 0, 0),
            "wCLOSE" => ColorRef(255, 128, 0),
            _ => level.ColorRgb
        };
    }

    private static int ColorRef(int r, int g, int b)
    {
        return (r & 0xFF) | ((g & 0xFF) << 8) | ((b & 0xFF) << 16);
    }

    private static string NormalizeDomLevelKey(string text)
    {
        return string.Join(" ", text.Trim().ToUpperInvariant()
            .Replace('_', ' ')
            .Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed class PreviewChartLayout
    {
        public List<MergePreviewBar> Bars { get; init; } = new();
        public double[] XCenters { get; init; } = Array.Empty<double>();
        public double PlotLeft { get; init; }
        public double PlotRight { get; init; }
    }

    private static PreviewChartLayout BuildPreviewChartLayout(
        List<MergePreviewBar> bars, double left, double width)
    {
        if (bars.Count == 0)
            return new PreviewChartLayout();

        int maxReadablePreviewBars = Math.Clamp((int)Math.Floor(width / 8.0),
            32, 160);
        List<MergePreviewBar> visibleBars = bars.Count > maxReadablePreviewBars
            ? bars.GetRange(bars.Count - maxReadablePreviewBars,
                maxReadablePreviewBars)
            : new List<MergePreviewBar>(bars);

        double plotInset = 8.0;
        double plotLeft = left + plotInset;
        double plotWidth = Math.Max(20.0, width - plotInset * 2.0);
        double[] xCenters = new double[visibleBars.Count];
        double[] bodyWidths = new double[visibleBars.Count];

        double maxVolume = 0.0;
        foreach (MergePreviewBar bar in visibleBars)
            maxVolume = Math.Max(maxVolume, Math.Max(1.0, bar.Volume));

        double minBodyWidth = 5.0;
        double maxBodyWidth = 34.0;
        double gap = 2.0;
        double totalWidth = gap * Math.Max(0, visibleBars.Count - 1);
        for (int i = 0; i < visibleBars.Count; ++i)
        {
            double ratio = maxVolume > 0.0
                ? Math.Clamp(visibleBars[i].Volume / maxVolume, 0.0, 1.0)
                : 0.0;
            ratio = Math.Sqrt(ratio);
            bodyWidths[i] = visibleBars.Count <= 1
                ? 34.0
                : minBodyWidth + (maxBodyWidth - minBodyWidth) * ratio;
            totalWidth += bodyWidths[i];
        }

        if (totalWidth > plotWidth)
        {
            double scale = plotWidth / totalWidth;
            gap *= scale;
            totalWidth = gap * Math.Max(0, visibleBars.Count - 1);
            for (int i = 0; i < visibleBars.Count; ++i)
            {
                bodyWidths[i] = Math.Max(3.5, bodyWidths[i] * scale);
                totalWidth += bodyWidths[i];
            }
        }

        double cursor = plotLeft + Math.Max(0.0, plotWidth - totalWidth);
        for (int i = 0; i < visibleBars.Count; ++i)
        {
            xCenters[i] = cursor + bodyWidths[i] * 0.5;
            cursor += bodyWidths[i] + gap;
        }

        return new PreviewChartLayout
        {
            Bars = visibleBars,
            XCenters = xCenters,
            PlotLeft = plotLeft,
            PlotRight = plotLeft + plotWidth
        };
    }

    private void DrawScalpAverageOverlay(ScalpAvgSnapshot? snapshot,
        List<MergePreviewBar> bars, Func<double, double> yForPrice,
        double left, double top, double width, double height)
    {
        if (snapshot == null || snapshot.SyntheticSignedQty == 0
            || snapshot.EffectiveAvgPrice <= 0.0 || bars.Count == 0)
        {
            return;
        }

        PreviewChartLayout layout = BuildPreviewChartLayout(bars, left, width);
        if (layout.Bars.Count == 0 || layout.XCenters.Length == 0)
            return;

        double bottom = top + height;
        Brush brush = snapshot.SyncMismatch
            ? BrushFor("#FF7A54")
            : (snapshot.FallbackUnverified ? BrushFor("#B48C2B")
                : BrushFor("#FFD700"));
        double stroke = snapshot.FallbackUnverified ? 2.0 : 3.0;
        DoubleCollection? dash = snapshot.FallbackUnverified
            ? new DoubleCollection { 5.0, 3.0 } : null;

        List<ScalpAvgStep> steps = snapshot.Steps
            .Where(step => step.EffectiveAvgPrice > 0.0)
            .OrderBy(step => step.TimeUnixMs)
            .ToList();
        if (steps.Count == 0)
        {
            steps.Add(new ScalpAvgStep(layout.Bars[^1].DateTimeMs,
                snapshot.EffectiveAvgPrice, snapshot.GrossAvgPrice,
                snapshot.CoreAvgPrice, snapshot.BankedCreditCurrency,
                snapshot.SyntheticSignedQty, snapshot.CoreQty,
                snapshot.OpenScalpQty, 0, 0));
        }

        double x = layout.PlotLeft;
        double currentPrice = steps[0].EffectiveAvgPrice;
        double currentY = Math.Clamp(yForPrice(currentPrice), top, bottom);
        if (!double.IsFinite(currentY))
            return;

        foreach (ScalpAvgStep step in steps)
        {
            double nextX = XForScalpStep(layout, step.TimeUnixMs);
            nextX = Math.Clamp(nextX, layout.PlotLeft, layout.PlotRight);
            if (nextX > x + 0.5)
                AddScalpAvgLine(x, nextX, currentY, currentY, brush, stroke,
                    dash);

            double nextY = Math.Clamp(yForPrice(step.EffectiveAvgPrice),
                top, bottom);
            if (double.IsFinite(nextY) && Math.Abs(nextY - currentY) > 0.5)
                AddScalpAvgLine(nextX, nextX, currentY, nextY, brush, stroke,
                    dash);

            x = nextX;
            currentY = double.IsFinite(nextY) ? nextY : currentY;
        }

        if (layout.PlotRight > x + 0.5)
            AddScalpAvgLine(x, layout.PlotRight, currentY, currentY, brush,
                stroke, dash);
    }

    private static double XForScalpStep(PreviewChartLayout layout,
        long timeUnixMs)
    {
        if (layout.Bars.Count == 0 || layout.XCenters.Length == 0)
            return layout.PlotRight;
        if (timeUnixMs <= 0)
            return layout.XCenters[^1];

        int best = 0;
        long bestDistance = long.MaxValue;
        for (int i = 0; i < layout.Bars.Count; ++i)
        {
            long distance = Math.Abs(layout.Bars[i].DateTimeMs - timeUnixMs);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }
        return layout.XCenters[Math.Clamp(best, 0, layout.XCenters.Length - 1)];
    }

    private void AddScalpAvgLine(double x1, double x2, double y1, double y2,
        Brush brush, double stroke, DoubleCollection? dash)
    {
        Line line = new()
        {
            X1 = x1,
            X2 = x2,
            Y1 = y1,
            Y2 = y2,
            Stroke = brush,
            StrokeThickness = stroke,
            StrokeDashArray = dash,
            StrokeStartLineCap = PenLineCap.Square,
            StrokeEndLineCap = PenLineCap.Square,
            Opacity = 0.98,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(line, 60);
        PriceActionCanvas.Children.Add(line);
    }

    private void DrawMergePreviewDebugOverlay(double left, double top,
        double width, double height)
    {
        Rectangle frame = new()
        {
            Width = width,
            Height = height,
            Stroke = Brushes.Magenta,
            StrokeThickness = 2.0,
            Fill = Brushes.Transparent,
            Opacity = 0.9,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(frame, left);
        Canvas.SetTop(frame, top);
        PriceActionCanvas.Children.Add(frame);

        Line marker = new()
        {
            X1 = left + 4.0,
            X2 = left + Math.Max(4.0, width - 4.0),
            Y1 = top + 10.0,
            Y2 = top + 10.0,
            Stroke = Brushes.Magenta,
            StrokeThickness = 3.0,
            Opacity = 0.95,
            IsHitTestVisible = false
        };
        PriceActionCanvas.Children.Add(marker);
    }

    private void DrawMergeReferenceLevels(MergePreviewBar bar, double width,
        double height, Func<double, double> yForPrice)
    {
        DrawPriceReferenceLine("H", bar.High, width, height, yForPrice,
            "#39FF88", 2.0);
        DrawPriceReferenceLine("L", bar.Low, width, height, yForPrice,
            "#FF5A66", 2.0);
        DrawPriceReferenceLine("O", bar.Open, width, height, yForPrice,
            "#DDE6F2", 1.0);
        DrawPriceReferenceLine("C", bar.Close, width, height, yForPrice,
            "#FFD64A", 1.5);
    }

    private void DrawPriceReferenceLine(string label, double price,
        double width, double height, Func<double, double> yForPrice,
        string color, double thickness)
    {
        double y = yForPrice(price);
        bool inView = double.IsFinite(y) && y >= 0.0 && y <= height;
        const double labelTopGuard = 100.0;
        double clampedY = double.IsFinite(y)
            ? Math.Clamp(y, labelTopGuard, height - 8.0)
            : labelTopGuard;
        Line line = new()
        {
            X1 = 0.0,
            X2 = width,
            Y1 = clampedY,
            Y2 = clampedY,
            Stroke = BrushFor(color),
            StrokeThickness = thickness,
            Opacity = inView ? 0.95 : 0.35,
            StrokeDashArray = inView ? null : new DoubleCollection { 4.0, 3.0 }
        };
        PriceActionCanvas.Children.Add(line);
        AddPreviewLabel($"{label} {price:0.00}" + (inView ? "" : " off"),
            10.0,
            Math.Clamp(clampedY - 15.0, labelTopGuard, height - 20.0),
            color, 11);
    }

    private void AddPreviewLabel(string text, double x, double y,
        string color, double fontSize)
    {
        TextBlock label = new()
        {
            Text = text,
            Foreground = BrushFor(color),
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Background = Brushes.Transparent
        };
        Canvas.SetLeft(label, x);
        Canvas.SetTop(label, y);
        PriceActionCanvas.Children.Add(label);
    }

    private void DrawPreviewChart(List<MergePreviewBar> bars, double left,
        double top, double width, double height, bool raw,
        Func<double, double>? yForPrice = null)
    {
        bool ladderAligned = yForPrice != null;
        if (!ladderAligned)
        {
            Rectangle frame = new()
            {
                Width = width,
                Height = height,
                Stroke = BrushFor(raw ? "#263141" : "#4A3D14"),
                StrokeThickness = raw ? 0.6 : 1.0,
                Fill = BrushFor("#05070A"),
                Opacity = raw ? 0.65 : 1.0
            };
            Canvas.SetLeft(frame, left);
            Canvas.SetTop(frame, top);
            PriceActionCanvas.Children.Add(frame);
        }

        if (bars.Count == 0)
            return;

        int maxReadablePreviewBars = raw
            ? 32
            : Math.Clamp((int)Math.Floor(width / 8.0), 32, 160);
        if (bars.Count > maxReadablePreviewBars)
            bars = bars.GetRange(bars.Count - maxReadablePreviewBars,
                maxReadablePreviewBars);

        double actualMin = double.PositiveInfinity;
        double actualMax = double.NegativeInfinity;
        foreach (MergePreviewBar bar in bars)
        {
            actualMin = Math.Min(actualMin, bar.Low);
            actualMax = Math.Max(actualMax, bar.High);
        }
        if (!double.IsFinite(actualMin) || !double.IsFinite(actualMax))
            return;

        double min = actualMin;
        double max = actualMax;
        double range = Math.Max(0.25, max - min);
        if (!ladderAligned)
        {
            double paddingFraction = bars.Count <= 2 ? 0.45 : 0.18;
            min -= range * paddingFraction;
            max += range * paddingFraction;
            range = Math.Max(0.25, max - min);
        }

        double plotInset = ladderAligned ? 8.0 : 16.0;
        double plotLeft = left + plotInset;
        double plotWidth = Math.Max(20.0, width - plotInset * 2.0);
        double plotTop = top + (ladderAligned ? 0.0 : plotInset);
        double plotHeight = Math.Max(20.0,
            height - (ladderAligned ? 0.0 : plotInset * 2.0));

        double yFor(double price)
        {
            if (yForPrice != null)
                return yForPrice(price);
            return plotTop + (max - price) / range * plotHeight;
        }

        double[] xCenters = new double[bars.Count];
        double[] bodyWidths = new double[bars.Count];
        if (raw)
        {
            const int comfortableSlots = 24;
            double step = plotWidth / Math.Max(comfortableSlots, bars.Count);
            step = Math.Clamp(step, 5.0, 14.0);
            double usedWidth = step * bars.Count;
            double startX = plotLeft + Math.Max(0.0, plotWidth - usedWidth);
            double bodyWidth = Math.Clamp(step * 0.66, 3.8, 8.0);
            for (int i = 0; i < bars.Count; ++i)
            {
                xCenters[i] = startX + step * i + step * 0.5;
                bodyWidths[i] = bodyWidth;
            }
        }
        else
        {
            double maxVolume = 0.0;
            foreach (MergePreviewBar bar in bars)
                maxVolume = Math.Max(maxVolume, Math.Max(1.0, bar.Volume));

            double minBodyWidth = ladderAligned ? 5.0 : 6.0;
            double maxBodyWidth = ladderAligned ? 34.0 : 42.0;
            double gap = ladderAligned ? 2.0 : 3.0;
            double totalWidth = gap * Math.Max(0, bars.Count - 1);
            for (int i = 0; i < bars.Count; ++i)
            {
                double ratio = maxVolume > 0.0
                    ? Math.Clamp(bars[i].Volume / maxVolume, 0.0, 1.0)
                    : 0.0;
                // A square-root response preserves the volume ranking without
                // letting one monster candle flatten every small context bar.
                ratio = Math.Sqrt(ratio);
                bodyWidths[i] = bars.Count <= 1
                    ? 34.0
                    : minBodyWidth + (maxBodyWidth - minBodyWidth) * ratio;
                totalWidth += bodyWidths[i];
            }

            if (totalWidth > plotWidth)
            {
                double scale = plotWidth / totalWidth;
                gap *= scale;
                totalWidth = gap * Math.Max(0, bars.Count - 1);
                for (int i = 0; i < bars.Count; ++i)
                {
                    bodyWidths[i] = Math.Max(3.5, bodyWidths[i] * scale);
                    totalWidth += bodyWidths[i];
                }
            }

            double cursor = plotLeft + Math.Max(0.0, plotWidth - totalWidth);
            for (int i = 0; i < bars.Count; ++i)
            {
                xCenters[i] = cursor + bodyWidths[i] * 0.5;
                cursor += bodyWidths[i] + gap;
            }
        }

        double pocVolumeSum = 0.0;
        double maxPocVolume = 0.0;
        int pocVolumeCount = 0;
        if (!raw)
        {
            foreach (MergePreviewBar bar in bars)
            {
                if (bar.PocVolume <= 0.0 || bar.PocPrice <= 0.0)
                    continue;
                if (bar.PocPrice < Math.Min(bar.Low, bar.High)
                    || bar.PocPrice > Math.Max(bar.Low, bar.High))
                {
                    continue;
                }

                pocVolumeSum += bar.PocVolume;
                maxPocVolume = Math.Max(maxPocVolume, bar.PocVolume);
                ++pocVolumeCount;
            }
        }
        double averagePocVolume = pocVolumeCount > 0
            ? pocVolumeSum / pocVolumeCount
            : 0.0;

        for (int i = 0; i < bars.Count; ++i)
        {
            MergePreviewBar bar = bars[i];
            double x = xCenters[i];
            double bodyWidth = bodyWidths[i];
            bool up = bar.Close >= bar.Open;
            Brush brush = up ? BrushFor("#00FF00") : BrushFor("#FF0000");
            if (raw && Math.Abs(bar.Close - bar.Open) < 0.000001)
                brush = BrushFor("#C8B64A");
            Brush wickBrush = raw ? brush : Brushes.White;

            double yHigh = yFor(bar.High);
            double yLow = yFor(bar.Low);
            double bottom = top + height;
            if (ladderAligned
                && (Math.Max(yHigh, yLow) < top
                    || Math.Min(yHigh, yLow) > bottom))
            {
                continue;
            }

            yHigh = Math.Clamp(yHigh, top, bottom);
            yLow = Math.Clamp(yLow, top, bottom);
            Line wick = new()
            {
                X1 = x,
                X2 = x,
                Y1 = yHigh,
                Y2 = yLow,
                Stroke = wickBrush,
                StrokeThickness = raw ? 0.8 : (bars.Count <= 1 ? 2.2 : 1.6),
                Opacity = raw ? 0.45 : 0.98
            };
            PriceActionCanvas.Children.Add(wick);

            double yOpen = Math.Clamp(yFor(bar.Open), top, bottom);
            double yClose = Math.Clamp(yFor(bar.Close), top, bottom);
            double bodyTop = Math.Min(yOpen, yClose);
            double bodyHeight = Math.Max(2.0, Math.Abs(yClose - yOpen));
            Rectangle body = new()
            {
                Width = bodyWidth,
                Height = bodyHeight,
                Fill = brush,
                Stroke = brush,
                StrokeThickness = raw ? 0.7 : 0.0,
                Opacity = raw ? 0.34 : 1.0
            };
            Canvas.SetLeft(body, x - bodyWidth * 0.5);
            Canvas.SetTop(body, bodyTop);
            PriceActionCanvas.Children.Add(body);

            if (!raw && averagePocVolume > 0.0 &&
                bar.PocVolume > averagePocVolume && bar.PocPrice > 0.0)
            {
                double yPoc = yFor(bar.PocPrice);
                if (!ladderAligned || (yPoc >= top && yPoc <= bottom))
                {
                    yPoc = Math.Clamp(yPoc, top, bottom);
                    double ratio = maxPocVolume > averagePocVolume
                        ? (bar.PocVolume - averagePocVolume)
                            / (maxPocVolume - averagePocVolume)
                        : 1.0;
                    double dotSize = 3.0 + 7.0 * Math.Clamp(ratio, 0.0, 1.0);
                    Ellipse pocDot = new()
                    {
                        Width = dotSize,
                        Height = dotSize,
                        Fill = Brushes.Yellow,
                        Stroke = BrushFor("#1A1200"),
                        StrokeThickness = 0.6,
                        Opacity = 0.95
                    };
                    Canvas.SetLeft(pocDot, x - dotSize * 0.5);
                    Canvas.SetTop(pocDot, yPoc - dotSize * 0.5);
                    PriceActionCanvas.Children.Add(pocDot);
                }
            }
        }
    }

    private void DrawVisibleBidAskHistogram(Func<long, double> rowCenterForTick,
        Dictionary<long, double> bidByTick, Dictionary<long, double> askByTick,
        double width, double height, double rowHeight)
    {
        const double stripWidth = PriceActionLiquidityStripWidth;
        double rightEdge = width - 4.0;
        double maxBarWidth = stripWidth - 8.0;
        int rowTicks = Math.Max(1, _activeLadderRowTicks);
        double maxQty = 0.0;
        HashSet<long> bidBuckets = new();
        HashSet<long> askBuckets = new();
        double maxStackQty = 1.0;
        foreach (KeyValuePair<long, double> kv in bidByTick)
        {
            long bucketTick = FloorToBucket(kv.Key, rowTicks);
            if (!bidBuckets.Add(bucketTick))
                continue;

            double y = rowCenterForTick(bucketTick);
            if (double.IsFinite(y) && y >= 0.0 && y <= height)
            {
                double bucketQty = SumBucket(bidByTick, bucketTick, rowTicks);
                maxQty = Math.Max(maxQty, HeatQtyWithMbo(bucketQty,
                    _depthBidMboByTick, bucketTick, rowTicks));
                maxStackQty = Math.Max(maxStackQty,
                    SumBucket(_depthBidStackByTick, bucketTick, rowTicks));
            }
        }
        foreach (KeyValuePair<long, double> kv in askByTick)
        {
            long bucketTick = FloorToBucket(kv.Key, rowTicks);
            if (!askBuckets.Add(bucketTick))
                continue;

            double y = rowCenterForTick(bucketTick);
            if (double.IsFinite(y) && y >= 0.0 && y <= height)
            {
                double bucketQty = SumBucket(askByTick, bucketTick, rowTicks);
                maxQty = Math.Max(maxQty, HeatQtyWithMbo(bucketQty,
                    _depthAskMboByTick, bucketTick, rowTicks));
                maxStackQty = Math.Max(maxStackQty,
                    SumBucket(_depthAskStackByTick, bucketTick, rowTicks));
            }
        }
        foreach (long tick in _depthBidMboByTick.Keys)
        {
            long bucketTick = FloorToBucket(tick, rowTicks);
            bidBuckets.Add(bucketTick);
            double y = rowCenterForTick(bucketTick);
            if (double.IsFinite(y) && y >= -rowHeight && y <= height + rowHeight)
            {
                maxQty = Math.Max(maxQty, HeatQtyWithMbo(0.0,
                    _depthBidMboByTick, bucketTick, rowTicks));
            }
        }
        foreach (long tick in _depthAskMboByTick.Keys)
        {
            long bucketTick = FloorToBucket(tick, rowTicks);
            askBuckets.Add(bucketTick);
            double y = rowCenterForTick(bucketTick);
            if (double.IsFinite(y) && y >= -rowHeight && y <= height + rowHeight)
            {
                maxQty = Math.Max(maxQty, HeatQtyWithMbo(0.0,
                    _depthAskMboByTick, bucketTick, rowTicks));
            }
        }
        if (maxQty <= 0.0)
            return;

        double barHeight = Math.Max(3.0, rowHeight - 2.0);
        foreach (long bucketTick in bidBuckets)
        {
            double y = rowCenterForTick(bucketTick);
            if (!double.IsFinite(y) || y < -rowHeight || y > height + rowHeight)
                continue;
            double bucketQty = SumBucket(bidByTick, bucketTick, rowTicks);
            double heatQty = HeatQtyWithMbo(bucketQty, _depthBidMboByTick,
                bucketTick, rowTicks);
            double stackQty = SumBucket(_depthBidStackByTick, bucketTick,
                rowTicks);
            double ratio = Math.Clamp(heatQty / maxQty,
                0.0, 1.0);
            double barWidth = Math.Max(4.0, maxBarWidth * ratio);
            Rectangle bid = new()
            {
                Width = barWidth,
                Height = barHeight,
                Fill = DepthLiquidityBrush(true, ratio),
                Opacity = 0.62 + ratio * 0.38
            };
            Canvas.SetLeft(bid, rightEdge - barWidth);
            Canvas.SetTop(bid, y - barHeight * 0.5);
            PriceActionCanvas.Children.Add(bid);
            AddDepthAddTip(stackQty, maxStackQty, rightEdge - barWidth, y,
                barWidth, barHeight, true);
            AddDepthHistogramSizeText(bucketQty, rightEdge - barWidth, y,
                barWidth, barHeight, ratio);
            DrawMboTagsOnHistogramBar(_depthBidMboOrdersByTick, bucketTick,
                rowTicks, y, rightEdge - barWidth, rightEdge, barHeight, true);
        }

        foreach (long bucketTick in askBuckets)
        {
            double y = rowCenterForTick(bucketTick);
            if (!double.IsFinite(y) || y < -rowHeight || y > height + rowHeight)
                continue;
            double bucketQty = SumBucket(askByTick, bucketTick, rowTicks);
            double heatQty = HeatQtyWithMbo(bucketQty, _depthAskMboByTick,
                bucketTick, rowTicks);
            double stackQty = SumBucket(_depthAskStackByTick, bucketTick,
                rowTicks);
            double ratio = Math.Clamp(heatQty / maxQty,
                0.0, 1.0);
            double barWidth = Math.Max(4.0, maxBarWidth * ratio);
            Rectangle ask = new()
            {
                Width = barWidth,
                Height = barHeight,
                Fill = DepthLiquidityBrush(false, ratio),
                Opacity = 0.62 + ratio * 0.38
            };
            Canvas.SetLeft(ask, rightEdge - barWidth);
            Canvas.SetTop(ask, y - barHeight * 0.5);
            PriceActionCanvas.Children.Add(ask);
            AddDepthAddTip(stackQty, maxStackQty, rightEdge - barWidth, y,
                barWidth, barHeight, false);
            AddDepthHistogramSizeText(bucketQty, rightEdge - barWidth, y,
                barWidth, barHeight, ratio);
            DrawMboTagsOnHistogramBar(_depthAskMboOrdersByTick, bucketTick,
                rowTicks, y, rightEdge - barWidth, rightEdge, barHeight, false);
        }
    }

    private void DrawRecentTradeSideStrips(Func<long, double> rowCenterForTick,
        double height, double rowHeight, int rowTicks, double stripLeft,
        double rightEdge)
    {
        HashSet<long> bidBuckets = BucketKeys(_depthRecentBidByTick, rowTicks);
        HashSet<long> askBuckets = BucketKeys(_depthRecentAskByTick, rowTicks);
        double maxRecentQty = 0.0;

        foreach (long bucketTick in bidBuckets)
        {
            double y = rowCenterForTick(bucketTick);
            if (!double.IsFinite(y) || y < -rowHeight || y > height + rowHeight)
                continue;

            maxRecentQty = Math.Max(maxRecentQty,
                SumBucket(_depthRecentBidByTick, bucketTick, rowTicks));
        }

        foreach (long bucketTick in askBuckets)
        {
            double y = rowCenterForTick(bucketTick);
            if (!double.IsFinite(y) || y < -rowHeight || y > height + rowHeight)
                continue;

            maxRecentQty = Math.Max(maxRecentQty,
                SumBucket(_depthRecentAskByTick, bucketTick, rowTicks));
        }

        if (maxRecentQty <= 0.0)
            return;

        double recentScaleMax = RecentBidAskScaleMax();
        double barHeight = Math.Max(4.0, rowHeight - 3.0);
        foreach (long bucketTick in bidBuckets)
        {
            double qty = SumBucket(_depthRecentBidByTick, bucketTick,
                rowTicks);
            DrawRecentTradeStrip(rowCenterForTick, height, rowHeight,
                stripLeft + 1.0, bucketTick, qty, recentScaleMax, barHeight,
                false);
        }

        foreach (long bucketTick in askBuckets)
        {
            double qty = SumBucket(_depthRecentAskByTick, bucketTick,
                rowTicks);
            DrawRecentTradeStrip(rowCenterForTick, height, rowHeight,
                rightEdge, bucketTick, qty, recentScaleMax, barHeight, true);
        }
    }

    private void DrawRecentTradeStrip(Func<long, double> rowCenterForTick,
        double height, double rowHeight, double anchorX, long bucketTick,
        double qty, double scaleMaxQty, double barHeight, bool isBuy)
    {
        if (qty <= 0.0 || scaleMaxQty <= 0.0)
            return;

        double y = rowCenterForTick(bucketTick);
        if (!double.IsFinite(y) || y < -rowHeight || y > height + rowHeight)
            return;

        double ratio = Math.Clamp(qty / scaleMaxQty, 0.0, 1.0);
        double width = Math.Clamp(4.0 + 20.0 * Math.Sqrt(ratio), 5.0, 24.0);
        Rectangle strip = new()
        {
            Width = width,
            Height = barHeight,
            Fill = BrushFor(isBuy ? "#00FF4A" : "#FF3040"),
            Stroke = BrushFor(isBuy ? "#B8FFD0" : "#FFC2C2"),
            StrokeThickness = ratio >= 0.70 ? 1.0 : 0.0,
            Opacity = Math.Clamp(0.50 + ratio * 0.45, 0.50, 0.95)
        };

        Canvas.SetLeft(strip, isBuy ? anchorX - width : anchorX);
        Canvas.SetTop(strip, y - barHeight * 0.5);
        Panel.SetZIndex(strip, 36);
        PriceActionCanvas.Children.Add(strip);
    }

    private void DrawMboTagsOnHistogramBar(
        Dictionary<long, List<double>> mboOrdersByTick, long bucketTick,
        int rowTicks, double rowCenter, double barLeft, double barRight,
        double barHeight, bool isBid)
    {
        List<double> orders = MboBucketOrders(mboOrdersByTick, bucketTick,
            rowTicks);
        if (orders.Count == 0)
            return;

        const double tagGap = 2.0;
        double tagHeight = Math.Clamp(barHeight - 1.0, 12.0, 17.0);
        double nextRight = barRight;
        int tagCount = Math.Min(MboTagsPerSide, orders.Count);
        for (int i = 0; i < tagCount; ++i)
        {
            double qty = orders[i];
            if (qty < 1.0)
                continue;

            string label = Math.Round(qty).ToString("0");
            double tagWidth = Math.Clamp(18.0 + label.Length * 7.0,
                25.0, 48.0);
            double tagLeft = Math.Max(barLeft, nextRight - tagWidth);
            if (tagLeft >= barRight - 1.0)
                break;

            Border tag = new()
            {
                Width = tagWidth,
                Height = tagHeight,
                Background = BrushFor(isBid ? "#11D5FF" : "#FF3448"),
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(1),
                Child = new TextBlock
                {
                    Text = label,
                    Foreground = isBid ? Brushes.Black : Brushes.White,
                    FontSize = Math.Clamp(tagHeight - 3.0, 9.0, 13.0),
                    FontWeight = FontWeights.Black,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                },
                Opacity = 0.98
            };

            Canvas.SetLeft(tag, tagLeft);
            Canvas.SetTop(tag, rowCenter - tagHeight * 0.5);
            Panel.SetZIndex(tag, 180);
            PriceActionCanvas.Children.Add(tag);

            nextRight = tagLeft - tagGap;
            if (nextRight <= barLeft + 2.0)
                break;
        }
    }

    private Brush DepthLiquidityBrush(bool isBid, double ratio)
    {
        if (isBid)
        {
            if (ratio >= 0.78)
                return BrushFor("#00B7FF");
            if (ratio >= 0.52)
                return BrushFor("#1689D6");
            if (ratio >= 0.28)
                return BrushFor("#0C5F99");
            return BrushFor("#07334F");
        }

        if (ratio >= 0.78)
            return BrushFor("#FF3030");
        if (ratio >= 0.52)
            return BrushFor("#D91D2B");
        if (ratio >= 0.28)
            return BrushFor("#8D1824");
        return BrushFor("#4A1017");
    }

    private void AddDepthHistogramSizeText(double qty, double barLeft,
        double rowCenter, double barWidth, double barHeight, double ratio)
    {
        if (qty < 1.0)
            return;

        string textValue = qty >= 100.0
            ? Math.Round(qty).ToString("0")
            : qty.ToString("0");
        TextBlock text = new()
        {
            Text = textValue,
            Foreground = Brushes.White,
            FontSize = Math.Clamp(barHeight - 4.0, 9.0, 12.0),
            FontWeight = FontWeights.Bold,
            Width = Math.Max(18.0, Math.Min(42.0, barWidth + 10.0)),
            Height = Math.Max(12.0, barHeight),
            TextAlignment = TextAlignment.Right,
            Opacity = ratio >= 0.25 ? 1.0 : 0.72
        };

        double left = Math.Max(0.0, barLeft + barWidth - text.Width - 2.0);
        Canvas.SetLeft(text, left);
        Canvas.SetTop(text, rowCenter - text.Height * 0.5 - 0.5);
        PriceActionCanvas.Children.Add(text);
    }

    private void AddDepthAddTip(double qty, double maxVisibleQty,
        double barLeft, double rowCenter, double barWidth, double barHeight,
        bool isBid)
    {
        if (qty < DepthChangeMinQty || maxVisibleQty <= 0.0)
            return;

        double pct = Math.Clamp(qty / maxVisibleQty, 0.0, 1.0);
        double maxTipWidth = Math.Max(1.0, Math.Min(26.0, barWidth));
        double minTipWidth = Math.Min(7.0, maxTipWidth);
        double tipWidth = Math.Clamp(7.0 + 18.0 * pct, minTipWidth,
            maxTipWidth);
        Rectangle tip = new()
        {
            Width = tipWidth,
            Height = barHeight,
            Fill = BrushFor(isBid ? "#00BFFF" : "#FF00E6"),
            Opacity = 0.95
        };
        Canvas.SetLeft(tip, barLeft);
        Canvas.SetTop(tip, rowCenter - barHeight * 0.5);
        PriceActionCanvas.Children.Add(tip);
    }

    private void DrawDomAlignedActivityRectangles(
        Func<long, double> rowCenterForTick, double tickSize, double width,
        double height)
    {
        if (_priceActionRawPrintScratch.Count == 0)
            return;

        const double left = 4.0;
        const double rightProfileWidth = 72.0;
        double chartWidth = Math.Max(30.0, width - rightProfileWidth - left);
        int columns = Math.Clamp((int)(chartWidth / 22.0), 14, 42);
        double columnWidth = chartWidth / columns;
        long bucketMs = 1000L;
        long newestMs = _priceActionRawPrintScratch[^1].DateTimeMs;
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long anchorMs = Math.Min(Math.Max(nowMs, newestMs),
            newestMs + bucketMs * 4L);
        long rightBucketMs = (anchorMs / bucketMs) * bucketMs;
        long oldestVisibleBucketMs = rightBucketMs - (columns - 1) * bucketMs;

        TimeActivityBucket[] buckets = new TimeActivityBucket[columns];
        int startPrint = Math.Max(0, _priceActionRawPrintScratch.Count - 360);
        for (int p = startPrint; p < _priceActionRawPrintScratch.Count; ++p)
        {
            TapePrint print = _priceActionRawPrintScratch[p];
            long printBucketMs = (print.DateTimeMs / bucketMs) * bucketMs;
            if (printBucketMs < oldestVisibleBucketMs
                || printBucketMs > rightBucketMs)
                continue;

            int column = columns - 1
                - (int)((rightBucketMs - printBucketMs) / bucketMs);
            ref TimeActivityBucket bucket = ref buckets[column];
            long tick = PriceToTick(print.Price, tickSize);
            bucket.HasPrints = true;
            bucket.LowTick = bucket.PrintCount == 0
                ? tick : Math.Min(bucket.LowTick, tick);
            bucket.HighTick = bucket.PrintCount == 0
                ? tick : Math.Max(bucket.HighTick, tick);
            if (print.Side > 0)
                bucket.BuyVolume += print.Volume;
            else
                bucket.SellVolume += print.Volume;
            bucket.PrintCount++;
        }

        for (int column = 0; column < columns; ++column)
        {
            TimeActivityBucket bucket = buckets[column];
            if (!bucket.HasPrints)
                continue;

            double highY = rowCenterForTick(bucket.HighTick);
            double lowY = rowCenterForTick(bucket.LowTick);
            if (!double.IsFinite(highY) || !double.IsFinite(lowY))
                continue;

            double x = left + column * columnWidth + columnWidth * 0.5;
            double total = bucket.BuyVolume + bucket.SellVolume;
        double heightPx = Math.Max(18.0, Math.Abs(lowY - highY) + 18.0);
            Rectangle activity = new()
            {
                Width = Math.Max(14.0, columnWidth * 1.04),
                Height = heightPx,
                RadiusX = 2,
                RadiusY = 2,
                Fill = BrushFor("#3A3A3A"),
                Stroke = bucket.BuyVolume >= bucket.SellVolume
                    ? BrushFor("#35F06F") : BrushFor("#FF6B70"),
                StrokeThickness = total >= 12.0 ? 1.2 : 0.6,
                Opacity = Math.Clamp(0.22 + total * 0.018, 0.30, 0.62)
            };
            Canvas.SetLeft(activity, x - activity.Width * 0.5);
            Canvas.SetTop(activity,
                Math.Clamp(Math.Min(highY, lowY) - heightPx * 0.5 + 6.0,
                    -4.0, height - heightPx + 4.0));
            PriceActionCanvas.Children.Add(activity);
        }
    }

    private struct TimeActivityBucket
    {
        public bool HasPrints;
        public long LowTick;
        public long HighTick;
        public double BuyVolume;
        public double SellVolume;
        public int PrintCount;
    }

    private void DrawDomAlignedPrintDots(Func<long, double> rowCenterForTick,
        double tickSize, double width, double height)
    {
        if (_priceActionRawPrintScratch.Count == 0)
            return;

        const double left = 4.0;
        const double rightProfileWidth = 72.0;
        double chartWidth = Math.Max(30.0, width - rightProfileWidth - left);
        const double tradeStep = 11.0;
        double activeWidth = Math.Min(chartWidth, 560.0);
        double activeLeft = left + chartWidth - activeWidth;
        int columns = Math.Clamp((int)(activeWidth / tradeStep), 20, 120);

        List<(TapePrint Print, long Tick, double Y)> visible = new();
        for (int p = _priceActionRawPrintScratch.Count - 1;
            p >= 0 && visible.Count < columns; --p)
        {
            TapePrint print = _priceActionRawPrintScratch[p];
            long tick = PriceToTick(print.Price, tickSize);
            double y = rowCenterForTick(tick);
            if (!double.IsFinite(y) || y < 0.0 || y > height)
                continue;

            visible.Add((print, tick, y));
        }

        visible.Reverse();
        int visiblePrints = visible.Count;
        int[] visualColumns = BuildStackedFlowColumns(visible);
        int visualColumnCount = visualColumns.Length == 0
            ? 0 : visualColumns[^1] + 1;
        double right = activeLeft + activeWidth - 8.0;
        double usedWidth =
            Math.Max(0.0, Math.Max(0, visualColumnCount - 1) * tradeStep + 30.0);
        double packedLeft = Math.Max(activeLeft, right - usedWidth);
        DrawPrintTimeColumnGrid(packedLeft, Math.Min(activeWidth, usedWidth),
            height, Math.Max(2, (int)(Math.Min(activeWidth, usedWidth) / 25.0)),
            25.0);
        DrawVisiblePrintClusterRectangles(visible, visualColumns, activeLeft,
            right, tradeStep, visualColumnCount, width, rightProfileWidth,
            height);
        for (int column = 0; column < visiblePrints; ++column)
        {
            TapePrint print = visible[column].Print;
            double x = right - (visualColumnCount - 1 - visualColumns[column])
                * tradeStep;
            double y = visible[column].Y;
            double radius = Math.Clamp(5.5 + Math.Sqrt(print.Volume) * 1.45,
                8.0, 15.0);
            Brush brush = print.Side > 0
                ? BrushFor("#35F06F") : BrushFor("#FF6B70");

            Ellipse dot = new()
            {
                Width = radius * 2.0,
                Height = radius * 2.0,
                Fill = brush,
                Stroke = BrushFor("#111820"),
                StrokeThickness = 1.4,
                Opacity = 0.98
            };
            double dotLeft = Math.Clamp(x - radius, activeLeft,
                width - rightProfileWidth - radius * 2.0);
            double dotTop = Math.Clamp(y - radius, 0.0,
                height - radius * 2.0);
            Canvas.SetLeft(dot, dotLeft);
            Canvas.SetTop(dot, dotTop);
            PriceActionCanvas.Children.Add(dot);

            int label = Math.Max(1, (int)Math.Round(print.Volume));
            TextBlock text = new()
            {
                Text = label.ToString(),
                Foreground = Brushes.White,
                FontSize = Math.Clamp(radius * 0.95, 9.5, 14.0),
                FontWeight = FontWeights.Bold,
                Width = radius * 2.0,
                Height = radius * 2.0,
                TextAlignment = TextAlignment.Center
            };
            Canvas.SetLeft(text, dotLeft);
            Canvas.SetTop(text, Math.Clamp(dotTop - 0.6, 0.0,
                height - radius * 2.0));
            PriceActionCanvas.Children.Add(text);
            AppendWpfTapeAudit("DRAW", print.Sequence, print.Side,
                print.Price, print.Volume, print.DateTimeMs,
                print.NumberOfTrades, print.Unbundled, visible[column].Tick,
                dotLeft + radius, dotTop + radius, true, column);
        }
    }

    private void DrawVisiblePrintClusterRectangles(
        List<(TapePrint Print, long Tick, double Y)> visible,
        int[] visualColumns, double activeLeft, double right, double tradeStep,
        int visualColumnCount, double width, double rightProfileWidth,
        double height)
    {
        if (visible.Count < 3 || visualColumns.Length != visible.Count)
            return;

        int groupStart = 0;
        for (int i = 1; i <= visible.Count; ++i)
        {
            bool split = i == visible.Count
                || visualColumns[i] - visualColumns[i - 1] > 2
                || Math.Abs(visible[i].Print.DateTimeMs
                    - visible[i - 1].Print.DateTimeMs) > 4500;
            if (!split)
                continue;

            DrawVisiblePrintClusterRectangle(visible, visualColumns, groupStart,
                i - 1, activeLeft, right, tradeStep, visualColumnCount, width,
                rightProfileWidth, height);
            groupStart = i;
        }
    }

    private void DrawVisiblePrintClusterRectangle(
        List<(TapePrint Print, long Tick, double Y)> visible,
        int[] visualColumns, int start, int end, double activeLeft,
        double right, double tradeStep, int visualColumnCount, double width,
        double rightProfileWidth, double height)
    {
        if (end - start + 1 < 3)
            return;

        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        double minX = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double buyVolume = 0.0;
        double sellVolume = 0.0;
        for (int i = start; i <= end; ++i)
        {
            TapePrint print = visible[i].Print;
            double x = right - (visualColumnCount - 1 - visualColumns[i])
                * tradeStep;
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, visible[i].Y);
            maxY = Math.Max(maxY, visible[i].Y);
            if (print.Side > 0)
                buyVolume += print.Volume;
            else
                sellVolume += print.Volume;
        }

        if (!double.IsFinite(minX) || !double.IsFinite(minY))
            return;

        double padX = 22.0;
        double padY = 26.0;
        double left = Math.Clamp(minX - padX, activeLeft,
            width - rightProfileWidth - 24.0);
        double rectWidth = Math.Clamp(maxX - minX + padX * 2.0, 48.0,
            Math.Max(48.0, width - rightProfileWidth - left));
        double top = Math.Clamp(minY - padY, 0.0, height - 24.0);
        double rectHeight = Math.Clamp(maxY - minY + padY * 2.0, 36.0,
            Math.Max(36.0, height - top));

        Rectangle zone = new()
        {
            Width = rectWidth,
            Height = rectHeight,
            RadiusX = 2,
            RadiusY = 2,
            Fill = BrushFor("#353535"),
            Stroke = buyVolume >= sellVolume
                ? BrushFor("#35F06F") : BrushFor("#FF6B70"),
            StrokeThickness = 0.8,
            Opacity = 0.58
        };
        Canvas.SetLeft(zone, left);
        Canvas.SetTop(zone, top);
        PriceActionCanvas.Children.Add(zone);
    }

    private static int[] BuildStackedFlowColumns(
        List<(TapePrint Print, long Tick, double Y)> visible)
    {
        int[] columns = new int[visible.Count];
        int currentColumn = 0;
        for (int i = 0; i < visible.Count; ++i)
        {
            if (i > 0 && ShouldStackFlowPrints(visible[i - 1].Print,
                    visible[i].Print))
            {
                columns[i] = currentColumn;
                continue;
            }

            if (i > 0)
                ++currentColumn;
            columns[i] = currentColumn;
        }

        return columns;
    }

    private static bool ShouldStackFlowPrints(TapePrint prior, TapePrint current)
    {
        if (prior.Side != current.Side)
            return false;

        long dt = Math.Abs(current.DateTimeMs - prior.DateTimeMs);
        return dt <= 1200;
    }

    private void DrawSierraDisplayZones(Func<long, double> rowCenterForTick,
        double tickSize, double width, double height)
    {
        const double rightProfileWidth = 72.0;
        foreach (DisplayZoneSnapshot zone in _displayZoneScratch)
        {
            if (zone.ZoneType == 1 && zone.Low > 0.0 && zone.High > 0.0)
            {
                double lowY = rowCenterForTick(PriceToTick(zone.Low, tickSize));
                double highY = rowCenterForTick(PriceToTick(zone.High, tickSize));
                if (!double.IsFinite(lowY) || !double.IsFinite(highY))
                    continue;

                double top = Math.Clamp(Math.Min(lowY, highY) - 22.0,
                    0.0, height - 24.0);
                double rectHeight = Math.Clamp(Math.Abs(lowY - highY) + 44.0,
                    36.0, Math.Max(36.0, height - top));
                Rectangle rect = new()
                {
                    Width = Math.Max(80.0, width - rightProfileWidth - 26.0),
                    Height = rectHeight,
                    RadiusX = 2,
                    RadiusY = 2,
                    Fill = BrushFor("#353535"),
                    Stroke = zone.Direction >= 0
                        ? BrushFor("#35F06F") : BrushFor("#FF6B70"),
                    StrokeThickness = 0.8,
                    Opacity = 0.58
                };
                Canvas.SetLeft(rect, 8.0);
                Canvas.SetTop(rect, top);
                PriceActionCanvas.Children.Add(rect);
            }
            else if (zone.ZoneType == 2)
            {
                DrawSierraFibLevel(rowCenterForTick, tickSize, width, height,
                    zone.Level1382, "1.382");
                DrawSierraFibLevel(rowCenterForTick, tickSize, width, height,
                    zone.Level1618, "1.618");
                DrawSierraFibLevel(rowCenterForTick, tickSize, width, height,
                    zone.Level2000, "2.0");
            }
        }
    }

    private void DrawSierraFibLevel(Func<long, double> rowCenterForTick,
        double tickSize, double width, double height, double price,
        string label)
    {
        if (price <= 0.0)
            return;

        double y = rowCenterForTick(PriceToTick(price, tickSize));
        if (!double.IsFinite(y) || y < 0.0 || y > height)
            return;

        Line line = new()
        {
            X1 = 12,
            X2 = Math.Max(36.0, width - 84.0),
            Y1 = y,
            Y2 = y,
            Stroke = BrushFor("#00FF33"),
            StrokeThickness = 1.4,
            Opacity = 0.90
        };
        PriceActionCanvas.Children.Add(line);

        TextBlock text = new()
        {
            Text = label,
            Foreground = BrushFor("#00FF33"),
            FontWeight = FontWeights.Bold,
            FontSize = 11.0
        };
        Canvas.SetLeft(text, Math.Max(16.0, width - 132.0));
        Canvas.SetTop(text, Math.Clamp(y - 14.0, 0.0, height - 18.0));
        PriceActionCanvas.Children.Add(text);
    }

    private void DrawSierraDisplayBubbles(Func<long, double> rowCenterForTick,
        double tickSize, double width, double height)
    {
        if (_displayBubbleScratch.Count == 0)
            return;

        const double rightProfileWidth = 72.0;
        const double columnStep = 14.0;
        double right = Math.Max(40.0, width - rightProfileWidth - 10.0);
        int newestColumn = 0;
        foreach (DisplayBubblePrint bubble in _displayBubbleScratch)
            newestColumn = Math.Max(newestColumn, bubble.ColumnIndex);

        DrawSierraDisplayBubbleClusters(rowCenterForTick, tickSize, width,
            height, rightProfileWidth, right, columnStep, newestColumn);

        foreach (DisplayBubblePrint bubble in _displayBubbleScratch)
        {
            double y = rowCenterForTick(PriceToTick(bubble.Price, tickSize));
            if (!double.IsFinite(y) || y < 0.0 || y > height)
                continue;

            int columnsFromNewest = newestColumn - bubble.ColumnIndex;
            double x = right - columnsFromNewest * columnStep;
            if (x < 0.0 || x > width - rightProfileWidth)
                continue;

            double radius = Math.Clamp(5.5 + Math.Sqrt(bubble.Volume) * 1.45,
                8.0, 15.0);
            Brush brush = bubble.Side > 0
                ? BrushFor("#35F06F") : BrushFor("#FF6B70");

            Ellipse dot = new()
            {
                Width = radius * 2.0,
                Height = radius * 2.0,
                Fill = brush,
                Stroke = BrushFor("#111820"),
                StrokeThickness = 1.4,
                Opacity = 0.98
            };
            Canvas.SetLeft(dot, x - radius);
            Canvas.SetTop(dot, y - radius);
            PriceActionCanvas.Children.Add(dot);

            TextBlock text = new()
            {
                Text = Math.Max(1, (int)Math.Round(bubble.Volume)).ToString(),
                Foreground = Brushes.White,
                FontSize = Math.Clamp(radius * 0.95, 9.5, 14.0),
                FontWeight = FontWeights.Bold,
                Width = radius * 2.0,
                Height = radius * 2.0,
                TextAlignment = TextAlignment.Center
            };
            Canvas.SetLeft(text, x - radius);
            Canvas.SetTop(text, y - radius - 0.6);
            PriceActionCanvas.Children.Add(text);
        }
    }

    private void DrawSierraDisplayBubbleClusters(
        Func<long, double> rowCenterForTick, double tickSize, double width,
        double height, double rightProfileWidth, double right,
        double columnStep, int newestColumn)
    {
        List<(DisplayBubblePrint Bubble, double X, double Y)> visible = new();
        foreach (DisplayBubblePrint bubble in _displayBubbleScratch)
        {
            double y = rowCenterForTick(PriceToTick(bubble.Price, tickSize));
            if (!double.IsFinite(y) || y < 0.0 || y > height)
                continue;

            int columnsFromNewest = newestColumn - bubble.ColumnIndex;
            double x = right - columnsFromNewest * columnStep;
            if (x < 0.0 || x > width - rightProfileWidth)
                continue;

            visible.Add((bubble, x, y));
        }

        if (visible.Count < 2)
            return;

        int groupStart = 0;
        for (int i = 1; i <= visible.Count; ++i)
        {
            bool split = i == visible.Count
                || visible[i].Bubble.ColumnIndex
                    - visible[i - 1].Bubble.ColumnIndex > 3
                || Math.Abs(visible[i].Bubble.DateTimeMs
                    - visible[i - 1].Bubble.DateTimeMs) > 4500;
            if (!split)
                continue;

            DrawSierraDisplayBubbleCluster(visible, groupStart, i - 1,
                width, rightProfileWidth, height, rowCenterForTick, tickSize);
            groupStart = i;
        }
    }

    private void DrawSierraDisplayBubbleCluster(
        List<(DisplayBubblePrint Bubble, double X, double Y)> visible,
        int start, int end, double width, double rightProfileWidth,
        double height, Func<long, double> rowCenterForTick, double tickSize)
    {
        if (end - start + 1 < 2)
            return;

        double minX = double.PositiveInfinity;
        double maxX = double.NegativeInfinity;
        double minY = double.PositiveInfinity;
        double maxY = double.NegativeInfinity;
        double lowPrice = double.PositiveInfinity;
        double highPrice = double.NegativeInfinity;
        double buyVolume = 0.0;
        double sellVolume = 0.0;

        for (int i = start; i <= end; ++i)
        {
            DisplayBubblePrint bubble = visible[i].Bubble;
            minX = Math.Min(minX, visible[i].X);
            maxX = Math.Max(maxX, visible[i].X);
            minY = Math.Min(minY, visible[i].Y);
            maxY = Math.Max(maxY, visible[i].Y);
            lowPrice = Math.Min(lowPrice, bubble.Price);
            highPrice = Math.Max(highPrice, bubble.Price);
            if (bubble.Side > 0)
                buyVolume += bubble.Volume;
            else
                sellVolume += bubble.Volume;
        }

        if (!double.IsFinite(minX) || !double.IsFinite(minY)
            || !double.IsFinite(lowPrice) || !double.IsFinite(highPrice))
        {
            return;
        }

        double padX = 20.0;
        double padY = 24.0;
        double left = Math.Clamp(minX - padX, 4.0,
            width - rightProfileWidth - 28.0);
        double rectWidth = Math.Clamp(maxX - minX + padX * 2.0, 44.0,
            Math.Max(44.0, width - rightProfileWidth - left - 4.0));
        double top = Math.Clamp(minY - padY, 0.0, height - 26.0);
        double rectHeight = Math.Clamp(maxY - minY + padY * 2.0, 34.0,
            Math.Max(34.0, height - top));
        bool buyDominant = buyVolume >= sellVolume;

        Rectangle rect = new()
        {
            Width = rectWidth,
            Height = rectHeight,
            RadiusX = 2,
            RadiusY = 2,
            Fill = BrushFor("#343434"),
            Stroke = buyDominant ? BrushFor("#35F06F") : BrushFor("#FF6B70"),
            StrokeThickness = 0.8,
            Opacity = 0.54
        };
        Canvas.SetLeft(rect, left);
        Canvas.SetTop(rect, top);
        Panel.SetZIndex(rect, 4);
        PriceActionCanvas.Children.Add(rect);

        double range = Math.Max(tickSize, highPrice - lowPrice);
        double anchor = buyDominant ? highPrice : lowPrice;
        double direction = buyDominant ? 1.0 : -1.0;
        DrawSierraFibLevel(rowCenterForTick, tickSize, width, height,
            anchor + direction * range * 0.382, "1.382");
        DrawSierraFibLevel(rowCenterForTick, tickSize, width, height,
            anchor + direction * range * 0.618, "1.618");
    }

    private void AppendWpfTapeAudit(string stage, uint sequence, int side,
        double price, double volume, long dateTimeMs, uint numberOfTrades,
        int unbundled, long priceTick, double x, double y, bool visible,
        int columnOrIndex)
    {
        if (!EnableTapeAuditLogging || sequence == 0)
            return;

        HashSet<uint> logged = stage == "DRAW"
            ? _loggedTapeDrawSequences : _loggedTapeReadSequences;
        if (!logged.Add(sequence))
            return;

        try
        {
            bool writeHeader = !File.Exists(WpfTapeAuditPath);
            using StreamWriter writer = new(WpfTapeAuditPath, append: true);
            if (writeHeader)
            {
                writer.WriteLine(
                    "source,stage,system_ms,sequence,side,price,price_tick,"
                    + "volume,number_of_trades,unbundled,record_dt_ms,"
                    + "visible,x,y,column_or_index,build");
            }

            writer.WriteLine(string.Join(",",
                "WPF",
                stage,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                sequence,
                side,
                price.ToString("0.##########"),
                priceTick,
                volume.ToString("0.##########"),
                numberOfTrades,
                unbundled,
                dateTimeMs,
                visible ? 1 : 0,
                double.IsFinite(x) ? x.ToString("0.###") : "",
                double.IsFinite(y) ? y.ToString("0.###") : "",
                columnOrIndex,
                AppBuild));
        }
        catch
        {
            // Audit logging must never interfere with trading UI rendering.
        }
    }

    private void DrawPrintTimeColumnGrid(double left, double chartWidth,
        double height, int columns, double columnWidth)
    {
        for (int column = 0; column <= columns; ++column)
        {
            double x = left + column * columnWidth;
            Line line = new()
            {
                X1 = x,
                X2 = x,
                Y1 = 0,
                Y2 = height,
                Stroke = BrushFor(column == columns ? "#263445" : "#111B25"),
                StrokeThickness = column == columns ? 1.2 : 0.7,
                Opacity = column % 3 == 0 ? 0.75 : 0.35
            };
            PriceActionCanvas.Children.Add(line);
        }
    }

    private void DrawDomAlignedFibTargets(Func<long, double> rowCenterForTick,
        double tickSize, double width, double height)
    {
        if (_priceActionBars.Count < 4)
            return;

        const double left = 4.0;
        const double rightProfileWidth = 146.0;
        List<FiveSecondBar> zones = new();
        int count = _priceActionBars.Count;
        int first = Math.Max(0, count - PriceActionMaxBars);
        int visible = count - first;
        double sum = 0.0;
        for (int i = first; i < count; ++i)
            sum += _priceActionBars[i].BuyVolume
                + _priceActionBars[i].SellVolume;
        double avg = visible > 0 ? sum / visible : 0.0;
        if (avg <= 0.0)
            return;

        for (int i = first; i < count; ++i)
        {
            FiveSecondBar bar = _priceActionBars[i];
            if (bar.BuyVolume + bar.SellVolume >= avg * 1.35)
                zones.Add(bar);
        }

        if (zones.Count < 2)
            return;

        FiveSecondBar a = zones[^2];
        FiveSecondBar b = zones[^1];
        double firstMid = (a.High + a.Low) * 0.5;
        double secondMid = (b.High + b.Low) * 0.5;
        bool up = secondMid >= firstMid;
        double swingLow = Math.Min(a.Low, b.Low);
        double swingHigh = Math.Max(a.High, b.High);
        double range = Math.Max(tickSize, swingHigh - swingLow);
        if (range <= 0.0)
            return;

        (double Price, string Label, string Color)[] levels = up
            ? new[]
            {
                (swingHigh, "1.0", "#B5C0CC"),
                (swingLow + range * 1.618, "1.618", "#20E050"),
                (swingLow + range * 2.0, "2.0", "#20E050")
            }
            : new[]
            {
                (swingLow, "1.0", "#B5C0CC"),
                (swingHigh - range * 1.618, "1.618", "#FF5D66"),
                (swingHigh - range * 2.0, "2.0", "#FF5D66")
            };

        foreach ((double price, string label, string color) in levels)
        {
            double y = rowCenterForTick(PriceToTick(price, tickSize));
            if (!double.IsFinite(y) || y < 2.0 || y > height - 2.0)
                continue;

            Line line = new()
            {
                X1 = left,
                X2 = width - rightProfileWidth - 7.0,
                Y1 = y,
                Y2 = y,
                Stroke = BrushFor(color),
                StrokeThickness = label is "1.618" or "2.0" ? 1.2 : 0.9,
                Opacity = label == "1.0" ? 0.55 : 0.88
            };
            PriceActionCanvas.Children.Add(line);

            TextBlock tag = new()
            {
                Text = label,
                Foreground = BrushFor(color),
                FontSize = 9,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(tag,
                Math.Max(left + 4.0, width - rightProfileWidth - 39.0));
            Canvas.SetTop(tag, Math.Clamp(y - 12.0, 0.0, height - 14.0));
            PriceActionCanvas.Children.Add(tag);
        }
    }

    private void PaintMockMarketDepth()
    {
        _mockMarket.Tick();
        DomSnapshot snap = _mockMarket.CurrentSnapshot;
        double tickSize = snap.TickSize > 0.0 ? snap.TickSize : 0.25;
        _lastBookBid = snap.Bid;
        _lastBookAsk = snap.Ask;
        _lastBookTickSize = tickSize;
        _positionAvgPrice = 0.0;
        _positionQty = 0;
        _lastFillPrice = 0.0;
        _lastFillSide = 0;

        ClearReusableDepthMaps();
        Dictionary<long, double> bidByTick = _depthBidByTick;
        Dictionary<long, double> askByTick = _depthAskByTick;
        Dictionary<long, double> recentBidByTick = _depthRecentBidByTick;
        Dictionary<long, double> recentAskByTick = _depthRecentAskByTick;

        foreach (DomLevel level in snap.Levels)
        {
            if (level.Price <= 0.0)
                continue;

            long tick = PriceToTick(level.Price, tickSize);
            if (level.BidQty > 0.0)
                bidByTick[tick] = level.BidQty;
            if (level.AskQty > 0.0)
                askByTick[tick] = level.AskQty;
            if (level.RecentBidQty > 0.0)
                recentBidByTick[tick] = level.RecentBidQty;
            if (level.RecentAskQty > 0.0)
                recentAskByTick[tick] = level.RecentAskQty;
        }
        UpdateDepthStacking(snap.Symbol, tickSize, bidByTick, askByTick);

        _lastBookSymbol = snap.Symbol;
        SetDepthHeaderSymbol(snap.Symbol);
        Dictionary<long, TapeBucket> tapeByTick =
            BuildTapeBucketsFromRecent(recentBidByTick, recentAskByTick);
        ApplyFollowerScaleToCurrentMarket(snap.LastPrice);
        double displayCenter = DisplayLadderCenter(snap.LastPrice, tickSize,
            snap.Bid, snap.Ask, bidByTick, askByTick, recentBidByTick,
            recentAskByTick, tapeByTick);
        PaintPriceLadder(displayCenter, snap.LastPrice, tickSize, snap.Bid,
            snap.Ask, bidByTick, askByTick, recentBidByTick, recentAskByTick,
            tapeByTick, Array.Empty<MarketStatsRow>());
        PublishScaleLinkFromVisibleDom(snap.Symbol, tickSize, displayCenter);
        RenderPriceActionPanel(tickSize, bidByTick, askByTick);
    }

    private void SeedMockRecentAround(double center, double tickSize)
    {
        if (center <= 0.0 || tickSize <= 0.0)
            return;

        _mockCenterTick = PriceToTick(center, tickSize);
        AdvanceMockTape(tickSize);
    }

    private static void MergeMockRecent(Dictionary<long, double> target,
        Dictionary<long, double> mock)
    {
        foreach (KeyValuePair<long, double> kv in mock)
        {
            target.TryGetValue(kv.Key, out double existing);
            target[kv.Key] = existing + kv.Value;
        }
    }

    private void ClearReusableDepthMaps()
    {
        _depthBidByTick.Clear();
        _depthAskByTick.Clear();
        _depthRecentBidByTick.Clear();
        _depthRecentAskByTick.Clear();
        _depthBidMboByTick.Clear();
        _depthAskMboByTick.Clear();
        _depthBidMboOrdersByTick.Clear();
        _depthAskMboOrdersByTick.Clear();
        _depthBidStackByTick.Clear();
        _depthAskStackByTick.Clear();
        _depthBidPullByTick.Clear();
        _depthAskPullByTick.Clear();
    }

    private void ResetDepthStacking()
    {
        _depthBidStackByTick.Clear();
        _depthAskStackByTick.Clear();
        _depthBidPullByTick.Clear();
        _depthAskPullByTick.Clear();
        _depthBidStackEvents.Clear();
        _depthAskStackEvents.Clear();
        _depthBidPullEvents.Clear();
        _depthAskPullEvents.Clear();
        _previousDepthBidByTick.Clear();
        _previousDepthAskByTick.Clear();
        _depthStackingReady = false;
        _depthStackingSymbol = "";
        _depthStackingTickSize = 0.0;
        _depthBidAddAverage = DepthChangeMinQty;
        _depthAskAddAverage = DepthChangeMinQty;
    }

    private void UpdateDepthStacking(string symbol, double tickSize,
        Dictionary<long, double> bidByTick, Dictionary<long, double> askByTick)
    {
        _depthBidStackByTick.Clear();
        _depthAskStackByTick.Clear();
        _depthBidPullByTick.Clear();
        _depthAskPullByTick.Clear();
        if (tickSize <= 0.0)
        {
            ResetDepthStacking();
            return;
        }

        bool reset = !_depthStackingReady
            || !string.Equals(_depthStackingSymbol, symbol,
                StringComparison.Ordinal)
            || Math.Abs(_depthStackingTickSize - tickSize) > 0.0000001;
        if (!reset)
        {
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            AddDepthIncreaseDeltas(bidByTick, _previousDepthBidByTick,
                _depthBidStackEvents, ref _depthBidAddAverage, nowMs);
            AddDepthIncreaseDeltas(askByTick, _previousDepthAskByTick,
                _depthAskStackEvents, ref _depthAskAddAverage, nowMs);
            ProjectDepthChangeEvents(_depthBidStackEvents,
                _depthBidStackByTick, nowMs);
            ProjectDepthChangeEvents(_depthAskStackEvents,
                _depthAskStackByTick, nowMs);
        }

        CopyDepthMap(bidByTick, _previousDepthBidByTick);
        CopyDepthMap(askByTick, _previousDepthAskByTick);
        _depthStackingReady = true;
        _depthStackingSymbol = symbol;
        _depthStackingTickSize = tickSize;
    }

    private static void AddDepthIncreaseDeltas(Dictionary<long, double> current,
        Dictionary<long, double> previous,
        Dictionary<long, DepthChangeEvent> stackEvents, ref double averageAdd,
        long nowMs)
    {
        foreach (KeyValuePair<long, double> kv in current)
        {
            previous.TryGetValue(kv.Key, out double prior);
            double added = kv.Value - prior;
            if (added <= 0.0)
                continue;

            double threshold = Math.Max(DepthChangeMinQty, averageAdd);
            averageAdd += (Math.Clamp(added, 1.0, 500.0) - averageAdd)
                * DepthAddAverageAlpha;
            if (added >= threshold)
                RecordDepthChange(stackEvents, kv.Key, added, nowMs);
        }
    }

    private static void RecordDepthChange(
        Dictionary<long, DepthChangeEvent> events, long tick, double qty,
        long nowMs)
    {
        if (!events.TryGetValue(tick, out DepthChangeEvent? existing))
        {
            events[tick] = new DepthChangeEvent
            {
                Qty = qty,
                LastMs = nowMs,
                ExpiresMs = nowMs + DepthChangeHoldMs
            };
            return;
        }

        existing.Qty = Math.Max(existing.Qty * 0.6, qty);
        existing.LastMs = nowMs;
        existing.ExpiresMs = nowMs + DepthChangeHoldMs;
    }

    private static void ProjectDepthChangeEvents(
        Dictionary<long, DepthChangeEvent> events,
        Dictionary<long, double> target, long nowMs)
    {
        foreach (long tick in events.Keys.ToList())
        {
            DepthChangeEvent change = events[tick];
            if (nowMs >= change.ExpiresMs)
            {
                events.Remove(tick);
                continue;
            }

            double remaining = Math.Clamp(
                (change.ExpiresMs - nowMs) / (double)DepthChangeHoldMs,
                0.0, 1.0);
            target[tick] = change.Qty * (0.35 + remaining * 0.65);
        }
    }

    private static void CopyDepthMap(Dictionary<long, double> source,
        Dictionary<long, double> target)
    {
        target.Clear();
        foreach (KeyValuePair<long, double> kv in source)
            target[kv.Key] = kv.Value;
    }

    private bool PaintMergePreviewDepthFallback(string status)
    {
        MergePreviewSnapshot? snapshot = TryReadMergePreviewSnapshot();
        if (snapshot == null)
            return false;

        if (!TryGetMergePreviewPriceRange(snapshot, out double low,
                out double high, out double close))
        {
            return false;
        }

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        double center = (low + high) * 0.5;
        double marketPrice = close > 0.0 ? close : center;
        bool resetScroll = !_mergePreviewLadderFallbackActive
            || Math.Abs(_lastMergePreviewLadderCenter - center)
                > tickSize * Math.Max(8, _ticksPerRow * 2);

        _mergePreviewLadderFallbackActive = true;
        _lastMergePreviewLadderCenter = center;
        if (resetScroll)
        {
            _ladderInitialized = false;
            _ladderRows = 0;
        }

        _positionAvgPrice = 0.0;
        _positionQty = 0;
        _lastFillPrice = 0.0;
        _lastFillSide = 0;
        ClearReusableDepthMaps();
        _tapeByTick.Clear();

        _lastBookSymbol = snapshot.Symbol;
        SetDepthHeaderSymbol(snapshot.Symbol);

        PaintPriceLadder(center, marketPrice, tickSize, 0.0, 0.0,
            _depthBidByTick, _depthAskByTick, _depthRecentBidByTick,
            _depthRecentAskByTick, _tapeByTick, Array.Empty<MarketStatsRow>(),
            allowFlowAlerts: false);
        if (resetScroll)
            ScheduleCenterDepthScroll();

        RenderPriceActionPanel(tickSize, _depthBidByTick, _depthAskByTick);
        return true;
    }

    private static bool TryGetMergePreviewPriceRange(
        MergePreviewSnapshot snapshot, out double low, out double high,
        out double close)
    {
        low = double.PositiveInfinity;
        high = double.NegativeInfinity;
        close = 0.0;

        List<MergePreviewBar> bars = snapshot.Merged.Count > 0
            ? snapshot.Merged : snapshot.Raw;
        foreach (MergePreviewBar bar in bars)
        {
            if (bar.Low > 0.0)
                low = Math.Min(low, bar.Low);
            if (bar.High > 0.0)
                high = Math.Max(high, bar.High);
        }

        if (bars.Count > 0)
            close = bars[^1].Close;

        return double.IsFinite(low) && double.IsFinite(high)
            && low > 0.0 && high >= low;
    }

    private void PaintMockDepth(string status)
    {
        const double tickSize = 0.25;
        AdvanceMockTape(tickSize);
        double center = _mockCenterTick * tickSize;
        double bid = center - tickSize;
        double ask = center;
        _lastBookBid = bid;
        _lastBookAsk = ask;
        _lastBookTickSize = tickSize;
        _positionAvgPrice = 0.0;
        _positionQty = 0;
        _lastFillPrice = 0.0;
        _lastFillSide = 0;
        ClearReusableDepthMaps();
        Dictionary<long, double> bidByTick = _depthBidByTick;
        Dictionary<long, double> askByTick = _depthAskByTick;

        long centerTick = PriceToTick(center, tickSize);
        for (int offset = -105; offset <= 105; ++offset)
        {
            long tick = centerTick + offset;
            int distance = Math.Abs(offset);
            double restingBase = Math.Max(1, 10 - distance / 9);
            double wave = 1 + (Math.Abs((offset * 17) % 7));

            if (tick <= PriceToTick(bid, tickSize))
                bidByTick[tick] = restingBase + wave;
            if (tick >= PriceToTick(ask, tickSize))
                askByTick[tick] = restingBase + 1 + Math.Abs((offset * 11) % 6);
        }

        _lastBookSymbol = "NQM6.CME";
        SetDepthHeaderSymbol(_lastBookSymbol);
        Dictionary<long, TapeBucket> tapeByTick =
            BuildTapeBucketsFromRecent(_mockRecentBidByTick,
                _mockRecentAskByTick);
        ApplyFollowerScaleToCurrentMarket(center);
        double displayCenter = DisplayLadderCenter(center, tickSize, bid, ask,
            bidByTick, askByTick, _mockRecentBidByTick, _mockRecentAskByTick,
            tapeByTick);
        PaintPriceLadder(displayCenter, center, tickSize, bid, ask, bidByTick,
            askByTick, _mockRecentBidByTick, _mockRecentAskByTick,
            tapeByTick, Array.Empty<MarketStatsRow>(), allowFlowAlerts: false);
        RenderPriceActionPanel(tickSize, bidByTick, askByTick);
    }

    private void AdvanceMockTape(double tickSize)
    {
        DateTime now = DateTime.UtcNow;
        if (_lastMockUpdate != DateTime.MinValue
            && (now - _lastMockUpdate).TotalMilliseconds < 70)
        {
            return;
        }
        _lastMockUpdate = now;

        DecayMockMap(_mockRecentBidByTick, 0.90);
        DecayMockMap(_mockRecentAskByTick, 0.90);

        int directionRoll = _mockRandom.Next(100);
        if (directionRoll < 14)
            _mockDirection = -_mockDirection;

        int driftRoll = _mockRandom.Next(100);
        if (driftRoll < 55)
            _mockLastTradeTick += _mockDirection;
        else if (driftRoll < 72)
            _mockLastTradeTick -= _mockDirection;

        const long maxDistanceFromCenter = 18;
        if (_mockLastTradeTick > _mockCenterTick + maxDistanceFromCenter)
        {
            _mockCenterTick += 4;
            _mockDirection = -1;
        }
        else if (_mockLastTradeTick < _mockCenterTick - maxDistanceFromCenter)
        {
            _mockCenterTick -= 4;
            _mockDirection = 1;
        }
        else if (Math.Abs(_mockLastTradeTick - _mockCenterTick) > 8)
        {
            _mockCenterTick += Math.Sign(_mockLastTradeTick - _mockCenterTick);
        }

        int prints = 5 + _mockRandom.Next(9);
        for (int i = 0; i < prints; ++i)
        {
            int spill = _mockRandom.Next(100) < 72
                ? 0 : _mockRandom.Next(-2, 3);
            long priceTick = _mockLastTradeTick + spill;
            double qty = 1 + _mockRandom.Next(1, 8);
            if (_mockRandom.Next(100) > 92)
                qty += 20 + _mockRandom.Next(35);

            bool askTrade = _mockDirection > 0
                ? _mockRandom.Next(100) < 78
                : _mockRandom.Next(100) < 22;

            if (priceTick > _mockLastTradeTick)
                askTrade = true;
            else if (priceTick < _mockLastTradeTick)
                askTrade = false;

            Dictionary<long, double> target = askTrade
                ? _mockRecentAskByTick : _mockRecentBidByTick;
            target.TryGetValue(priceTick, out double existing);
            target[priceTick] = existing + qty;
        }
    }

    private static void DecayMockMap(Dictionary<long, double> map, double factor)
    {
        List<long> remove = new();
        foreach (KeyValuePair<long, double> kv in map)
        {
            double next = kv.Value * factor;
            if (next < 0.75)
                remove.Add(kv.Key);
            else
                map[kv.Key] = next;
        }

        foreach (long key in remove)
            map.Remove(key);
    }

    private void ClearDepthRows()
    {
        for (int i = 0; i < _ladderBidQtyTexts.Count; ++i)
        {
            _ladderTapeTexts[i].Text = "";
            _ladderDeltaTexts[i].Text = "";
            if (i < _ladderMarketStatsTexts.Count)
                _ladderMarketStatsTexts[i].Text = "";
            _ladderBidQtyTexts[i].Text = "";
            _ladderPriceTexts[i].Text = "";
            _ladderRecentBidTexts[i].Text = "";
            _ladderRecentAskTexts[i].Text = "";
            _ladderAskQtyTexts[i].Text = "";
            if (i < _ladderTapeBars.Count)
            {
                _ladderTapeBars[i].Background = Brushes.Transparent;
                _ladderTapeBars[i].Margin =
                    TapeHiddenBarMargin(DomColumnWidth(DomColumnId.Tape));
            }
        }

        if (_rowStateValid.Length > 0)
            Array.Clear(_rowStateValid, 0, _rowStateValid.Length);
    }

    private double DisplayLadderCenter(double desiredCenter, double tickSize,
        double bestBid, double bestAsk, Dictionary<long, double> bidByTick,
        Dictionary<long, double> askByTick,
        Dictionary<long, double> recentBidByTick,
        Dictionary<long, double> recentAskByTick,
        Dictionary<long, TapeBucket> tapeByTick)
    {
        if (desiredCenter <= 0.0 || tickSize <= 0.0)
            return desiredCenter;
        if (IsLadderMotionLocked()
            && _ladderInitialized
            && _lastLadderCenter > 0.0)
        {
            return _lastLadderCenter;
        }
        if (!_ladderInitialized || _lastLadderCenter <= 0.0)
            return desiredCenter;
        if (_manualLadderCenter > 0.0 && double.IsFinite(_manualLadderCenter))
            return _manualLadderCenter;

        // Do not auto-follow the market during normal DOM updates. Linked
        // Sierra charts make every small DOM recenter very visible and jerky;
        // the ladder now moves only from explicit user actions such as W
        // recenter, mouse-wheel scroll, or range/tick changes.
        return _lastLadderCenter;
    }

    private double SmartFollowSupport(int direction, long marketTick,
        int rowTicks, double tickSize, double bestBid, double bestAsk,
        Dictionary<long, double> bidByTick, Dictionary<long, double> askByTick,
        Dictionary<long, double> recentBidByTick,
        Dictionary<long, double> recentAskByTick,
        Dictionary<long, TapeBucket> tapeByTick)
    {
        int nearTicks = Math.Max(1, rowTicks) * SmartFollowNearRows;
        int stackTicks = Math.Max(1, rowTicks) * SmartFollowStackRows;
        long bidTick = bestBid > 0.0 ? PriceToTick(bestBid, tickSize)
            : marketTick - rowTicks;
        long askTick = bestAsk > 0.0 ? PriceToTick(bestAsk, tickSize)
            : marketTick + rowTicks;

        double recentBuy = SumRange(recentAskByTick, marketTick - nearTicks,
            marketTick + nearTicks);
        double recentSell = SumRange(recentBidByTick, marketTick - nearTicks,
            marketTick + nearTicks);
        TapeBucket tape = SumTapeRange(tapeByTick, marketTick - nearTicks,
            marketTick + nearTicks);
        recentBuy += tape.BuyVolume;
        recentSell += tape.SellVolume;

        double bidStack = SumRange(bidByTick, bidTick - stackTicks, bidTick);
        double askStack = SumRange(askByTick, askTick, askTick + stackTicks);
        double flowTotal = recentBuy + recentSell;
        double stackTotal = bidStack + askStack;
        double flowBias = flowTotal > 0.0
            ? (recentBuy - recentSell) / flowTotal : 0.0;
        double stackBias = stackTotal > 0.0
            ? (bidStack - askStack) / stackTotal : 0.0;

        double aligned = direction > 0
            ? flowBias * 0.65 + stackBias * 0.35
            : -flowBias * 0.65 - stackBias * 0.35;
        return Math.Clamp((aligned + 1.0) * 0.5, 0.0, 1.0);
    }

    private static double SumRange(Dictionary<long, double> values,
        long firstTick, long lastTick)
    {
        if (values.Count == 0)
            return 0.0;
        if (lastTick < firstTick)
            (firstTick, lastTick) = (lastTick, firstTick);

        double sum = 0.0;
        for (long tick = firstTick; tick <= lastTick; ++tick)
        {
            if (values.TryGetValue(tick, out double value))
                sum += value;
        }
        return sum;
    }

    private static TapeBucket SumTapeRange(Dictionary<long, TapeBucket> values,
        long firstTick, long lastTick)
    {
        if (values.Count == 0)
            return new TapeBucket();
        if (lastTick < firstTick)
            (firstTick, lastTick) = (lastTick, firstTick);

        TapeBucket sum = new();
        for (long tick = firstTick; tick <= lastTick; ++tick)
        {
            if (!values.TryGetValue(tick, out TapeBucket bucket))
                continue;
            sum.BuyVolume += bucket.BuyVolume;
            sum.SellVolume += bucket.SellVolume;
        }
        return sum;
    }

    private bool IsLadderMotionLocked()
    {
        return _orderDragActive
            || _hoverColumnId is DomColumnId.Bid or DomColumnId.Ask;
    }

    private void PaintPriceLadder(double center, double marketPrice,
        double tickSize,
        double bestBid, double bestAsk, Dictionary<long, double> bidByTick,
        Dictionary<long, double> askByTick,
        Dictionary<long, double> recentBidByTick,
        Dictionary<long, double> recentAskByTick,
        Dictionary<long, TapeBucket> tapeByTick,
        IReadOnlyList<MarketStatsRow>? marketStatsRows = null,
        bool allowFlowAlerts = true)
    {
        if (center <= 0.0 || tickSize <= 0.0)
            return;

        long centerTick = PriceToTick(center, tickSize);
        int rowTicks = EffectiveLadderRowTicks(tickSize);
        _activeLadderRowTicks = rowTicks;
        ApplyLadderRangeZoom(tickSize, rowTicks);
        if (_ladderRows <= 0)
        {
            _ladderRows = 201;
            BuildDepthGrid();
        }
        EnsurePaintBuffers();
        int halfRows = _ladderRows / 2;
        long centerBucketTick = FloorToBucket(centerTick, rowTicks);
        long topTick = centerBucketTick + halfRows * rowTicks;
        long bidTick = bestBid > 0.0 ? PriceToTick(bestBid, tickSize) : long.MinValue;
        long askTick = bestAsk > 0.0 ? PriceToTick(bestAsk, tickSize) : long.MaxValue;
        double observedMaxAbsDelta = 1.0;
        double maxTapeActivity = 1.0;
        double observedRecentBidMax = 0.0;
        double observedRecentAskMax = 0.0;
        long tapeRenderNowMs = TapeRenderNowMs();
        for (int row = 0; row < _ladderRows; ++row)
        {
            long tick = topTick - row * rowTicks;
            double runningDelta = SumBucket(_runningDeltaByTick, tick,
                rowTicks);
            TapeBucket tapePreview = SumTapeBucket(tapeByTick, tick, rowTicks);
            double recentBidPreview = SumBucket(recentBidByTick, tick,
                rowTicks);
            double recentAskPreview = SumBucket(recentAskByTick, tick,
                rowTicks);
            double bidPreview = SumBucket(bidByTick, tick, rowTicks);
            double askPreview = SumBucket(askByTick, tick, rowTicks);
            double bidHeatPreview = HeatQtyWithMbo(bidPreview,
                _depthBidMboByTick, tick, rowTicks);
            double askHeatPreview = HeatQtyWithMbo(askPreview,
                _depthAskMboByTick, tick, rowTicks);
            _paintTapeBuckets[row] = tapePreview;
            _paintBidHighRows[row] =
                bidHeatPreview >= HighLiquidityClusterQty;
            _paintAskHighRows[row] =
                askHeatPreview >= HighLiquidityClusterQty;
            observedMaxAbsDelta = Math.Max(observedMaxAbsDelta,
                Math.Abs(runningDelta));
            observedRecentBidMax = Math.Max(observedRecentBidMax,
                Math.Max(recentBidPreview, tapePreview.SellVolume));
            observedRecentAskMax = Math.Max(observedRecentAskMax,
                Math.Max(recentAskPreview, tapePreview.BuyVolume));
            if (tapePreview.PrintCount > 0)
            {
                double activity = tapePreview.BuyVolume
                    + tapePreview.SellVolume;
                maxTapeActivity = Math.Max(maxTapeActivity, activity);
            }
        }
        MarkHighLiquidityClusters(_paintBidHighRows, _paintBidClusterRows,
            _ladderRows);
        MarkHighLiquidityClusters(_paintAskHighRows, _paintAskClusterRows,
            _ladderRows);
        if (observedMaxAbsDelta >= RunningDeltaBaselineMin)
        {
            double clampedObserved = Math.Clamp(observedMaxAbsDelta,
                RunningDeltaBaselineMin, RunningDeltaBaselineMax);
            _runningDeltaScaleBaseline = _runningDeltaScaleBaseline <= 0.0
                ? clampedObserved
                : _runningDeltaScaleBaseline
                    + (clampedObserved - _runningDeltaScaleBaseline)
                    * RunningDeltaBaselineAlpha;
        }
        double maxAbsDelta = Math.Max(observedMaxAbsDelta,
            _runningDeltaScaleBaseline);
        double recentBidAskScaleMax =
            UpdateRecentBidAskScaleBaseline(tapeRenderNowMs,
                observedRecentBidMax, observedRecentAskMax)
            * RecentBidAskFullWidthMultiplier;

        double deltaColumnWidth = DomColumnWidth(DomColumnId.Delta);
        double tapeColumnWidth = DomColumnWidth(DomColumnId.Tape);
        double recentBidColumnWidth = DomColumnWidth(DomColumnId.RecentBid);
        double recentAskColumnWidth = DomColumnWidth(DomColumnId.RecentAsk);
        Brush gridLineBrush = DomBrushCache.Get(Color.FromRgb(0, 60, 66));
        Brush clusterBorderBrush = BrushFor("#FFD400");
        Thickness defaultCellBorder = new(0, 0, 0, 1);
        int firstVisibleDepthRow = 0;
        int lastVisibleDepthRow = Math.Max(0, _ladderRows - 1);
        if (DepthScroll != null && _ladderRowHeight > 0.0)
        {
            double viewportHeight = DepthScroll.ViewportHeight > 0.0
                ? DepthScroll.ViewportHeight
                : DepthScroll.ActualHeight;
            if (viewportHeight > 0.0)
            {
                firstVisibleDepthRow = Math.Clamp(
                    (int)Math.Floor(DepthScroll.VerticalOffset
                        / _ladderRowHeight),
                    0, Math.Max(0, _ladderRows - 1));
                lastVisibleDepthRow = Math.Clamp(
                    (int)Math.Ceiling((DepthScroll.VerticalOffset
                        + viewportHeight) / _ladderRowHeight),
                    firstVisibleDepthRow, Math.Max(0, _ladderRows - 1));
            }
        }
        double maxVisibleDepthQty = 1.0;
        double maxVisibleStackQty = 1.0;
        for (int row = firstVisibleDepthRow; row <= lastVisibleDepthRow; ++row)
        {
            long tick = topTick - row * rowTicks;
            double bidVisibleQty = SumBucket(bidByTick, tick, rowTicks);
            double askVisibleQty = SumBucket(askByTick, tick, rowTicks);
            maxVisibleDepthQty = Math.Max(maxVisibleDepthQty,
                HeatQtyWithMbo(bidVisibleQty, _depthBidMboByTick, tick,
                    rowTicks));
            maxVisibleDepthQty = Math.Max(maxVisibleDepthQty,
                HeatQtyWithMbo(askVisibleQty, _depthAskMboByTick, tick,
                    rowTicks));
            maxVisibleStackQty = Math.Max(maxVisibleStackQty,
                SumBucket(_depthBidStackByTick, tick, rowTicks));
            maxVisibleStackQty = Math.Max(maxVisibleStackQty,
                SumBucket(_depthAskStackByTick, tick, rowTicks));
        }

        for (int row = 0; row < _ladderRows; ++row)
        {
            long tick = topTick - row * rowTicks;
            double price = tick * tickSize;
            _ladderPrices[row] = price;

            double bidQty = SumBucket(bidByTick, tick, rowTicks);
            double askQty = SumBucket(askByTick, tick, rowTicks);
            double bidHeatQty = HeatQtyWithMbo(bidQty, _depthBidMboByTick,
                tick, rowTicks);
            double askHeatQty = HeatQtyWithMbo(askQty, _depthAskMboByTick,
                tick, rowTicks);
            double bidStackQty = SumBucket(_depthBidStackByTick, tick,
                rowTicks);
            double askStackQty = SumBucket(_depthAskStackByTick, tick,
                rowTicks);
            double recentBidQty = SumBucket(recentBidByTick, tick, rowTicks);
            double recentAskQty = SumBucket(recentAskByTick, tick, rowTicks);
            TapeBucket tapeBucket = _paintTapeBuckets[row];
            double smartRecentBidQty = Math.Max(recentBidQty,
                tapeBucket.SellVolume);
            double smartRecentAskQty = Math.Max(recentAskQty,
                tapeBucket.BuyVolume);
            bool hasBid = bidQty > 0.0;
            bool hasAsk = askQty > 0.0;
            long recentBidAgeMs = SmartRecentAgeMs(tapeRenderNowMs,
                tapeBucket.LastSellDateTimeMs, recentBidQty);
            long recentAskAgeMs = SmartRecentAgeMs(tapeRenderNowMs,
                tapeBucket.LastBuyDateTimeMs, recentAskQty);
            bool hasRecentBid = smartRecentBidQty > 0.0
                && recentBidAgeMs < RecentCellLifetimeMs;
            bool hasRecentAsk = smartRecentAskQty > 0.0
                && recentAskAgeMs < RecentCellLifetimeMs;
            bool hasTape = tapeBucket.PrintCount > 0
                && tapeBucket.LastVolume > 0.0;
            double delta = SumBucket(_runningDeltaByTick, tick, rowTicks);
            bool hasDelta = Math.Abs(delta) >= 0.5;
            string labelText = LabelsTextForBucket(tick, rowTicks,
                out int labelColorRgb);
            bool hasLabel = labelText.Length > 0;
            string qqqText = QqqTextForBucket(tick, rowTicks,
                out int qqqColorRgb);
            bool hasQqq = qqqText.Length > 0;
            string buyOrderLabel = WorkingOrderLabelAtPrice(price, rowTicks,
                tickSize, true);
            string sellOrderLabel = WorkingOrderLabelAtPrice(price, rowTicks,
                tickSize, false);

            ref RowRenderState s = ref _stagedRows[row];
            s.TapeText = hasTape
                ? FormatTapeVolume(tapeBucket.LastVolume) : "";
            s.LabelText = labelText;
            s.QqqText = qqqText;
            s.MarketStatsText = "";
            s.PriceText = price.ToString("0.00");
            s.BidText = hasBid ? bidQty.ToString("0") : "";
            s.AskText = hasAsk ? askQty.ToString("0") : "";
            s.RecentBidText = hasRecentBid
                ? smartRecentBidQty.ToString("0") : "";
            s.RecentAskText = hasRecentAsk
                ? smartRecentAskQty.ToString("0") : "";
            s.DeltaText = hasDelta ? delta.ToString("+0;-0") : "";
            s.DeltaFs = 11.0;
            s.DeltaLineHeight = 0.0;
            s.PnlText = TradePnlTextAtPrice(price, out Brush pnlFg,
                out Brush pnlBg);
            s.PnlFg = pnlFg;
            s.PnlCellBg = pnlBg;
            s.BidOrderVisible = buyOrderLabel.Length > 0;
            s.BidOrderText = buyOrderLabel;
            s.AskOrderVisible = sellOrderLabel.Length > 0;
            s.AskOrderText = sellOrderLabel;
            s.BidAddVisible = bidStackQty >= DepthChangeMinQty;
            s.AskAddVisible = askStackQty >= DepthChangeMinQty;
            s.BidAddText = s.BidAddVisible ? $"+{bidStackQty:0}" : "";
            s.AskAddText = s.AskAddVisible ? $"+{askStackQty:0}" : "";
            s.BidAddWidth = s.BidAddVisible
                ? LiquidityAddMarkerWidth(bidStackQty, maxVisibleStackQty)
                : 0.0;
            s.AskAddWidth = s.AskAddVisible
                ? LiquidityAddMarkerWidth(askStackQty, maxVisibleStackQty)
                : 0.0;

            if (hasDelta)
            {
                Brush deltaBrush = BrushFor(DeltaRgb(delta, maxAbsDelta));
                s.DeltaFg = Brushes.White;
                s.DeltaBarBg = deltaBrush;
            }
            else
            {
                s.DeltaFg = Brushes.White;
                s.DeltaBarBg = Brushes.Transparent;
            }

            s.DeltaCellBg = BrushFor("#050505");
            if (s.PnlCellBg == null)
                s.PnlCellBg = BrushFor("#050505");
            s.TapeCellBg = BrushFor("#050505");
            s.LabelCellBg = hasLabel ? BrushFor("#161207")
                : BrushFor("#050505");
            s.LabelFg = hasLabel ? BrushForColorRef(labelColorRgb, "#FFD45A")
                : BrushFor("#6A5B2B");
            s.LabelFw = hasLabel ? FontWeights.Black
                : FontWeights.SemiBold;
            s.QqqCellBg = hasQqq ? BrushFor("#061720")
                : BrushFor("#050505");
            s.QqqFg = hasQqq ? BrushForColorRef(qqqColorRgb, "#77E7FF")
                : BrushFor("#25434B");
            s.QqqFw = hasQqq ? FontWeights.Black
                : FontWeights.SemiBold;
            s.MarketStatsCellBg = BrushFor("#050505");
            s.MarketStatsFg = BrushFor("#343A43");
            s.MarketStatsFw = FontWeights.SemiBold;
            s.TapeBarBg = hasTape
                ? BrushFor(TapeShade(tapeBucket, tapeRenderNowMs))
                : Brushes.Transparent;
            s.TapeBarMargin = hasTape
                ? TapeProfileMargin(tapeBucket, maxTapeActivity,
                    tapeColumnWidth)
                : TapeHiddenBarMargin(tapeColumnWidth);
            s.TapeFg = TapeTextBrush(tapeBucket, hasTape);
            s.TapeFw = hasTape && tapeBucket.LastVolume >= 10.0
                ? FontWeights.Black : FontWeights.Bold;
            s.DeltaBarMargin = DeltaProfileMargin(delta, maxAbsDelta,
                deltaColumnWidth);
            s.BidQtyFg = BrushFor("#A8D8FF");
            s.AskQtyFg = BrushFor("#FFD6D6");
            s.RecentBidFg = hasRecentBid
                ? BrushFor(RecentBidTextShade(recentBidAgeMs))
                : BrushFor("#6E2C32");
            s.RecentAskFg = hasRecentAsk
                ? BrushFor(RecentAskTextShade(recentAskAgeMs))
                : BrushFor("#2A7050");
            s.BidQtyFw = FontWeights.SemiBold;
            s.AskQtyFw = FontWeights.SemiBold;
            s.BidCellBg = BrushFor(hasBid
                ? BidShade(bidHeatQty, maxVisibleDepthQty)
                : "#05253F");
            s.RecentBidCellBg =
                BrushFor(hasRecentBid ? "#100508" : "#050505");
            s.RecentAskCellBg =
                BrushFor(hasRecentAsk ? "#04120A" : "#050505");
            s.RecentBidBarBg = hasRecentBid
                ? BrushFor(RecentBidShade(smartRecentBidQty, recentBidAgeMs,
                    recentBidAskScaleMax))
                : Brushes.Transparent;
            s.RecentAskBarBg = hasRecentAsk
                ? BrushFor(RecentAskShade(smartRecentAskQty, recentAskAgeMs,
                    recentBidAskScaleMax))
                : Brushes.Transparent;
            s.RecentBidBarMargin = hasRecentBid
                ? RecentProfileMargin(smartRecentBidQty, recentBidAskScaleMax,
                    recentBidColumnWidth, anchorRight: true)
                : RecentHiddenBarMargin(recentBidColumnWidth,
                    anchorRight: true);
            s.RecentAskBarMargin = hasRecentAsk
                ? RecentProfileMargin(smartRecentAskQty, recentBidAskScaleMax,
                    recentAskColumnWidth, anchorRight: false)
                : RecentHiddenBarMargin(recentAskColumnWidth,
                    anchorRight: false);
            s.AskCellBg = BrushFor(hasAsk
                ? AskShade(askHeatQty, maxVisibleDepthQty)
                : AskShade(0.0, maxVisibleDepthQty));
            bool bidCluster = _paintBidClusterRows[row];
            bool askCluster = _paintAskClusterRows[row];
            s.BidCellBorder = bidCluster ? clusterBorderBrush : gridLineBrush;
            s.AskCellBorder = askCluster ? clusterBorderBrush : gridLineBrush;
            s.BidCellBorderThickness = bidCluster
                ? LiquidityClusterBorder(row, _paintBidClusterRows)
                : defaultCellBorder;
            s.AskCellBorderThickness = askCluster
                ? LiquidityClusterBorder(row, _paintAskClusterRows)
                : defaultCellBorder;
            s.PriceCellBg = BrushFor(tick >= bidTick && tick <= askTick
                ? "#171717" : "#050505");
            s.PriceFg = Brushes.White;
            s.PriceFw = FontWeights.SemiBold;
            s.PriceFs = 11;
            int landmarkWeight = HoverLandmarkWeight(tick, rowTicks, tickSize);
            if (landmarkWeight > 0)
            {
                s.PriceFw = landmarkWeight >= 3
                    ? FontWeights.Black : FontWeights.ExtraBold;
                s.PriceFs = landmarkWeight >= 3 ? 13 : 12;
                s.PriceFg = landmarkWeight >= 3
                    ? Brushes.Orange : BrushFor("#FFD480");
                s.PriceCellBg = landmarkWeight >= 3
                    ? BrushFor("#211400") : BrushFor("#141008");
            }
            (s.RowLineBrush, s.RowLineThickness) =
                PointGridLine(tick, rowTicks, tickSize);
        }

        double markerPrice = marketPrice > 0.0 ? marketPrice : center;
        long lastTick = PriceToTick(markerPrice, tickSize);
        MarkBidAskRows(bidTick, askTick, tickSize, rowTicks);
        MarkMarketRow(lastTick, tickSize, rowTicks, "#FFFFFF");
        if (_positionQty != 0 && _positionAvgPrice > 0.0)
        {
            long avgTick = PriceToTick(_positionAvgPrice, tickSize);
            MarkAverageEntryRow(avgTick, tickSize, rowTicks);
        }
        if (_lastFillSide != 0 && _lastFillPrice > 0.0)
        {
            long fillTick = PriceToTick(_lastFillPrice, tickSize);
            MarkLastFillRow(fillTick, tickSize, rowTicks);
        }
        if (allowFlowAlerts)
        {
            EvaluateVisibleFlowVoiceAlert(recentBidByTick, recentAskByTick,
                topTick, rowTicks);
        }
        ApplyRunningDeltaSummaryToStagedRows(firstVisibleDepthRow,
            lastVisibleDepthRow, deltaColumnWidth);

        for (int row = 0; row < _ladderRows; ++row)
        {
            ref RowRenderState staged = ref _stagedRows[row];
            if (_rowDiffEnabled && _rowStateValid[row]
                && staged.Matches(in _rowStates[row]))
            {
                continue;
            }

            ApplyRowState(row, in staged);
            _rowStates[row] = staged;
            _rowStateValid[row] = true;
        }

        RenderMarketStatsPanel(marketStatsRows, topTick, rowTicks, tickSize,
            markerPrice);

        if (!_ladderInitialized)
        {
            _ladderInitialized = true;
            _lastLadderCenter = center;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (DepthScroll == null)
                    return;
                double targetOffset = ClampDepthScrollOffset(
                    halfRows * _ladderRowHeight - DepthScroll.ViewportHeight * 0.5);
                DepthScroll.ScrollToVerticalOffset(targetOffset);
            }), DispatcherPriority.Background);
        }
        else
        {
            _lastLadderCenter = center;
        }
    }

    private void ApplyRowState(int row, in RowRenderState s)
    {
        _ladderTapeTexts[row].Text = s.TapeText;
        _ladderLabelTexts[row].Text = s.LabelText;
        _ladderQqqTexts[row].Text = s.QqqText;
        _ladderMarketStatsTexts[row].Text = s.MarketStatsText;
        _ladderPriceTexts[row].Text = s.PriceText;
        _ladderPnlTexts[row].Text = s.PnlText;
        _ladderBidQtyTexts[row].Text = s.BidText;
        _ladderAskQtyTexts[row].Text = s.AskText;
        _ladderRecentBidTexts[row].Text = s.RecentBidText;
        _ladderRecentAskTexts[row].Text = s.RecentAskText;
        _ladderDeltaTexts[row].Text = s.DeltaText;

        _ladderBidOrderMarkers[row].Visibility = s.BidOrderVisible
            ? Visibility.Visible : Visibility.Collapsed;
        _ladderBidOrderTexts[row].Text = s.BidOrderText;
        ApplyOrderMarkerSizing(_ladderBidOrderMarkers[row],
            _ladderBidOrderTexts[row], s.BidOrderText);
        _ladderAskOrderMarkers[row].Visibility = s.AskOrderVisible
            ? Visibility.Visible : Visibility.Collapsed;
        _ladderAskOrderTexts[row].Text = s.AskOrderText;
        ApplyOrderMarkerSizing(_ladderAskOrderMarkers[row],
            _ladderAskOrderTexts[row], s.AskOrderText);
        _ladderBidAddMarkers[row].Visibility = s.BidAddVisible
            ? Visibility.Visible : Visibility.Collapsed;
        _ladderBidAddMarkers[row].Width = s.BidAddWidth;
        _ladderBidAddTexts[row].Text = s.BidAddText;
        _ladderAskAddMarkers[row].Visibility = s.AskAddVisible
            ? Visibility.Visible : Visibility.Collapsed;
        _ladderAskAddMarkers[row].Width = s.AskAddWidth;
        _ladderAskAddTexts[row].Text = s.AskAddText;

        _ladderDeltaTexts[row].Foreground = s.DeltaFg;
        _ladderDeltaTexts[row].FontSize = s.DeltaFs > 0.0
            ? s.DeltaFs : 11.0;
        _ladderDeltaTexts[row].LineHeight = s.DeltaLineHeight > 0.0
            ? s.DeltaLineHeight : double.NaN;
        _ladderDeltaTexts[row].TextTrimming = s.DeltaLineHeight > 0.0
            ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        _ladderPnlTexts[row].Foreground = s.PnlFg;
        _ladderTapeTexts[row].Foreground = s.TapeFg;
        _ladderTapeTexts[row].FontWeight = s.TapeFw;
        _ladderLabelTexts[row].Foreground = s.LabelFg;
        _ladderLabelTexts[row].FontWeight = s.LabelFw;
        _ladderQqqTexts[row].Foreground = s.QqqFg;
        _ladderQqqTexts[row].FontWeight = s.QqqFw;
        _ladderMarketStatsTexts[row].Foreground = s.MarketStatsFg;
        _ladderMarketStatsTexts[row].FontWeight = s.MarketStatsFw;
        _ladderBidQtyTexts[row].Foreground = s.BidQtyFg;
        _ladderBidQtyTexts[row].FontWeight = s.BidQtyFw;
        _ladderAskQtyTexts[row].Foreground = s.AskQtyFg;
        _ladderAskQtyTexts[row].FontWeight = s.AskQtyFw;
        _ladderRecentBidTexts[row].Foreground = s.RecentBidFg;
        _ladderRecentAskTexts[row].Foreground = s.RecentAskFg;

        _ladderDeltaCells[row].Background = s.DeltaCellBg;
        _ladderPnlCells[row].Background = s.PnlCellBg;
        _ladderTapeCells[row].Background = s.TapeCellBg;
        _ladderLabelCells[row].Background = s.LabelCellBg;
        _ladderQqqCells[row].Background = s.QqqCellBg;
        _ladderMarketStatsCells[row].Background = s.MarketStatsCellBg;
        _ladderTapeBars[row].Background = s.TapeBarBg;
        _ladderTapeBars[row].Margin = s.TapeBarMargin;
        _ladderDeltaBars[row].Background = s.DeltaBarBg;
        _ladderDeltaBars[row].Margin = s.DeltaBarMargin;
        _ladderBidCells[row].Background = s.BidCellBg;
        _ladderBidCells[row].BorderBrush = s.BidCellBorder;
        _ladderBidCells[row].BorderThickness = s.BidCellBorderThickness;
        _ladderRecentBidCells[row].Background = s.RecentBidCellBg;
        _ladderRecentAskCells[row].Background = s.RecentAskCellBg;
        _ladderRecentBidBars[row].Background = s.RecentBidBarBg;
        _ladderRecentBidBars[row].Margin = s.RecentBidBarMargin;
        _ladderRecentAskBars[row].Background = s.RecentAskBarBg;
        _ladderRecentAskBars[row].Margin = s.RecentAskBarMargin;
        _ladderAskCells[row].Background = s.AskCellBg;
        _ladderAskCells[row].BorderBrush = s.AskCellBorder;
        _ladderAskCells[row].BorderThickness = s.AskCellBorderThickness;

        _ladderPriceCells[row].Background = s.PriceCellBg;
        _ladderPriceTexts[row].Foreground = s.PriceFg;
        _ladderPriceTexts[row].FontWeight = s.PriceFw;
        _ladderPriceTexts[row].FontSize = s.PriceFs;

        _ladderRowLines[row].BorderBrush = s.RowLineBrush;
        _ladderRowLines[row].BorderThickness = s.RowLineThickness;
    }

    private string TradePnlTextAtPrice(double price, out Brush foreground,
        out Brush background)
    {
        foreground = BrushFor("#8B94A6");
        background = BrushFor("#050505");
        if (_positionQty == 0 || _positionAvgPrice <= 0.0 || price <= 0.0)
            return "";

        double pnl = (price - _positionAvgPrice) * _positionQty
            * PointValueForCurrentSymbol();
        if (Math.Abs(pnl) < 0.5)
        {
            foreground = Brushes.White;
            return "0";
        }

        if (pnl > 0.0)
        {
            foreground = BrushFor("#BFFFE0");
            background = BrushFor("#052215");
            return $"+{pnl:0}";
        }

        foreground = BrushFor("#FFD2D2");
        background = BrushFor("#26080A");
        return pnl.ToString("0");
    }

    private double PointValueForCurrentSymbol()
    {
        string symbol = !string.IsNullOrWhiteSpace(_lastBookSymbol)
            ? _lastBookSymbol
            : (DepthStatusText?.Text ?? "");
        if (symbol.Contains("MNQ", StringComparison.OrdinalIgnoreCase))
            return 2.0;
        if (symbol.Contains("MES", StringComparison.OrdinalIgnoreCase))
            return 5.0;
        if (symbol.Contains("M2K", StringComparison.OrdinalIgnoreCase))
            return 5.0;
        if (symbol.Contains("NQ", StringComparison.OrdinalIgnoreCase))
            return 20.0;
        if (symbol.Contains("ES", StringComparison.OrdinalIgnoreCase))
            return 50.0;
        return 1.0;
    }

    private static void ApplyOrderMarkerSizing(Border marker,
        TextBlock textBlock, string text)
    {
        bool isStop = text.Contains("STP", StringComparison.Ordinal)
            || text.StartsWith("STOP", StringComparison.Ordinal);
        marker.Width = isStop ? 50 : 21;
        textBlock.FontSize = isStop ? 8.5 : 11;
    }

    private static double LiquidityAddMarkerWidth(double qty,
        double maxVisibleQty)
    {
        if (qty < DepthChangeMinQty)
            return 0.0;

        double pct = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0)
            : 0.0;
        return 18.0 + 34.0 * pct;
    }

    private string WorkingOrderLabelAtPrice(double price, int rowTicks,
        double tickSize, bool isBuy)
    {
        if (_workingOrders.Count == 0)
            return "";

        long rowTick = PriceToTick(price, tickSize);
        int width = Math.Max(1, rowTicks);
        int regularQty = 0;
        int stopQty = 0;
        int parentStopQty = 0;
        foreach (WorkingOrderMarker marker in _workingOrders.Values)
        {
            if (marker.IsBuy != isBuy)
                continue;
            long markerTick = PriceToTick(marker.Price, tickSize);
            if (FloorToBucket(markerTick, width) == rowTick)
            {
                if (marker.IsDomBracket && !marker.IsLimit)
                    stopQty += marker.Qty;
                else if (!marker.IsDomBracket && !marker.IsLimit)
                    parentStopQty += marker.Qty;
                else
                    regularQty += marker.Qty;
            }
        }

        if (stopQty > 0)
            return $"STOP {stopQty}";
        if (parentStopQty > 0)
            return isBuy ? $"BSTP {parentStopQty}" : $"SSTP {parentStopQty}";
        if (regularQty > 0)
            return isBuy ? $"B{regularQty}" : $"S{regularQty}";
        return "";
    }

    private void MarkBidAskRows(long bidTick, long askTick, double tickSize,
        int rowTicks)
    {
        for (int row = 0; row < _ladderRows; ++row)
        {
            long rowTick = PriceToTick(_ladderPrices[row], tickSize);
            if (TickInBucket(bidTick, rowTick, rowTicks))
            {
                _stagedRows[row].BidCellBg = BrushFor("#18A6FF");
                _stagedRows[row].BidQtyFg = Brushes.White;
                _stagedRows[row].BidQtyFw = FontWeights.Bold;
            }
            if (TickInBucket(askTick, rowTick, rowTicks))
            {
                _stagedRows[row].AskCellBg = BrushFor("#FF2E2E");
                _stagedRows[row].AskQtyFg = Brushes.White;
                _stagedRows[row].AskQtyFw = FontWeights.Bold;
            }
        }
    }

    private void MarkMarketRow(long marketTick, double tickSize,
        int rowTicks, string color)
    {
        for (int row = 0; row < _ladderRows; ++row)
        {
            long rowTick = PriceToTick(_ladderPrices[row], tickSize);
            if (!TickInBucket(marketTick, rowTick, rowTicks))
                continue;
            _stagedRows[row].RowLineBrush = BrushFor(color);
            _stagedRows[row].RowLineThickness = new Thickness(0, 1, 0, 1);
            _stagedRows[row].PriceCellBg = BrushFor("#EDEDED");
            _stagedRows[row].PriceFg = Brushes.Black;
            _stagedRows[row].PriceFw = FontWeights.Bold;
            return;
        }
    }

    private void MarkAverageEntryRow(long avgTick, double tickSize,
        int rowTicks)
    {
        for (int row = 0; row < _ladderRows; ++row)
        {
            long rowTick = PriceToTick(_ladderPrices[row], tickSize);
            if (!TickInBucket(avgTick, rowTick, rowTicks))
                continue;

            RowRenderState s = _stagedRows[row];
            s.RowLineBrush = BrushFor("#00E5FF");
            s.RowLineThickness = new Thickness(0, 2, 0, 2);
            s.PriceCellBg = BrushFor("#00313A");
            s.PriceFg = Brushes.White;
            s.PriceFw = FontWeights.Black;
            s.PriceText = $"AVG {_positionAvgPrice:0.00}";
            s.PnlText = $"AVG {_positionQty:+0;-0}";
            s.PnlFg = Brushes.White;
            s.PnlCellBg = BrushFor("#004A58");
            _stagedRows[row] = s;
            return;
        }
    }

    private void MarkLastFillRow(long fillTick, double tickSize,
        int rowTicks)
    {
        for (int row = 0; row < _ladderRows; ++row)
        {
            long rowTick = PriceToTick(_ladderPrices[row], tickSize);
            if (!TickInBucket(fillTick, rowTick, rowTicks))
                continue;

            bool buyFill = _lastFillSide > 0;
            RowRenderState s = _stagedRows[row];
            s.RowLineBrush = BrushFor(buyFill ? "#39FF88" : "#FF5A66");
            s.RowLineThickness = new Thickness(0, 2, 0, 2);
            s.PriceCellBg = BrushFor(buyFill ? "#064323" : "#4A1118");
            s.PriceFg = Brushes.White;
            s.PriceFw = FontWeights.Black;
            s.PriceText = buyFill
                ? $"B@{_lastFillPrice:0.00}"
                : $"S@{_lastFillPrice:0.00}";
            _stagedRows[row] = s;
            return;
        }
    }

    private void EvaluateVisibleFlowVoiceAlert(
        Dictionary<long, double> recentBidByTick,
        Dictionary<long, double> recentAskByTick,
        long topTick, int rowTicks)
    {
        if (!SoundAlertsEnabled())
        {
            _lastVoiceAlertStatus = "SOUND off";
            return;
        }

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (nowMs - _lastFlowAlertSampleMs < FlowAlertSampleMinMs)
            return;
        _lastFlowAlertSampleMs = nowMs;

        int width = Math.Max(1, rowTicks);
        double recentBid = 0.0;
        double recentAsk = 0.0;
        for (int row = 0; row < _ladderRows; ++row)
        {
            long bucketTick = topTick - row * width;
            recentBid += SumBucket(recentBidByTick, bucketTick, width);
            recentAsk += SumBucket(recentAskByTick, bucketTick, width);
        }

        double netDelta = recentAsk - recentBid;
        _flowAlertSamples.Enqueue(new FlowAlertSample(nowMs, netDelta));
        while (_flowAlertSamples.Count > 0
            && nowMs - _flowAlertSamples.Peek().UnixMs > FlowAlertWindowMs)
        {
            _flowAlertSamples.Dequeue();
        }

        if (_flowAlertSamples.Count < 2
            || nowMs - _flowAlertSamples.Peek().UnixMs < FlowAlertWarmupMs)
        {
            long warmupMs = _flowAlertSamples.Count == 0
                ? 0 : nowMs - _flowAlertSamples.Peek().UnixMs;
            _lastVoiceAlertStatus =
                $"VOICE warm {Math.Min(FlowAlertWarmupMs, warmupMs) / 1000}s";
            return;
        }
        if (nowMs - _lastFlowAlertSpeakMs < FlowAlertCooldownMs)
        {
            _lastVoiceAlertStatus = "VOICE cooldown";
            return;
        }

        double sumAbs = 0.0;
        double sumAbsSquared = 0.0;
        foreach (FlowAlertSample sample in _flowAlertSamples)
        {
            double abs = Math.Abs(sample.NetDelta);
            sumAbs += abs;
            sumAbsSquared += abs * abs;
        }

        double count = _flowAlertSamples.Count;
        double avgAbs = sumAbs / count;
        if (avgAbs < FlowAlertMinAverage)
        {
            _lastVoiceAlertStatus = "VOICE low flow";
            return;
        }

        double variance = Math.Max(0.0, sumAbsSquared / count
            - avgAbs * avgAbs);
        double stdAbs = Math.Sqrt(variance);
        double currentAbs = Math.Abs(netDelta);
        if (currentAbs < avgAbs + stdAbs)
        {
            _lastVoiceAlertStatus =
                $"VOICE {currentAbs:0}/{avgAbs + stdAbs:0}";
            return;
        }

        int percentOver = (int)Math.Round(
            ((currentAbs - avgAbs) / avgAbs) * 100.0);
        if (percentOver <= 0)
            return;

        string side = netDelta >= 0.0 ? "Buying" : "Selling";
        SpeakVoiceAlert($"{side} {percentOver}%");
        _lastFlowAlertSpeakMs = nowMs;
    }

    private (Brush, Thickness) PointGridLine(long bucketTick,
        int rowTicks, double tickSize)
    {
        string color = "";
        int thickness = 0;

        for (int i = 0; i < Math.Max(1, rowTicks); ++i)
        {
            double price = (bucketTick + i) * tickSize;
            if (ShouldDrawEsPointSeparators()
                && NearPointLevel(PositiveModulo(price, 5.0), 0.0))
            {
                color = "#FFA500";
                thickness = 1;
                break;
            }

            double mod100 = PositiveModulo(price, 100.0);
            if (NearPointLevel(mod100, 0.0) || NearPointLevel(mod100, 50.0))
            {
                color = "#FFA500";
                thickness = 2;
                break;
            }
            if (NearPointLevel(mod100, 25.0) || NearPointLevel(mod100, 75.0))
            {
                if (thickness < 1)
                {
                    color = "#FFA500";
                    thickness = 1;
                }
                continue;
            }

            double mod10 = PositiveModulo(price, 10.0);
            if (NearPointLevel(mod10, 0.0))
            {
                if (thickness < 1)
                {
                    color = "#414141";
                    thickness = 1;
                }
                continue;
            }

            double mod5 = PositiveModulo(price, 5.0);
            if (NearPointLevel(mod5, 0.0) && thickness == 0)
            {
                color = "#232323";
                thickness = 1;
            }
        }

        return thickness > 0
            ? (BrushFor(color), new Thickness(0, thickness, 0, 0))
            : ((Brush)Brushes.Transparent, new Thickness(0));
    }

    private int HoverLandmarkWeight(long bucketTick, int rowTicks,
        double tickSize)
    {
        if (_hoverPriceTick == long.MinValue || tickSize <= 0.0)
            return 0;

        double hoverPrice = _hoverPriceTick * tickSize;
        for (int i = 0; i < Math.Max(1, rowTicks); ++i)
        {
            double price = (bucketTick + i) * tickSize;
            double distance = _hoverLookDirection > 0
                ? price - hoverPrice
                : hoverPrice - price;
            if (distance < -0.0001 || distance > 15.0001)
                continue;

            double mod5 = PositiveModulo(price, 5.0);
            if (!NearPointLevel(mod5, 0.0))
                continue;

            double mod100 = PositiveModulo(price, 100.0);
            if (NearPointLevel(mod100, 0.0)
                || NearPointLevel(mod100, 50.0))
            {
                return 4;
            }

            double mod10 = PositiveModulo(price, 10.0);
            if (NearPointLevel(mod10, 0.0))
                return distance <= (_hoverLookDirection > 0 ? 5.0 : 3.0)
                    ? 3 : 2;

            return distance <= (_hoverLookDirection > 0 ? 7.5 : 5.0)
                ? 2 : 1;
        }

        return 0;
    }

    private static double PositiveModulo(double value, double divisor)
    {
        double result = value % divisor;
        return result < 0.0 ? result + divisor : result;
    }

    private static bool NearPointLevel(double value, double target)
    {
        return Math.Abs(value - target) < 0.0001;
    }

    private static long PriceToTick(double price, double tickSize)
    {
        if (tickSize <= 0.0)
            return 0;
        return (long)Math.Floor(price / tickSize + 0.5);
    }

    private static double RoundToTick(double price, double tickSize)
        => PriceToTick(price, tickSize) * tickSize;

    private int EffectiveLadderRowTicks(double tickSize)
    {
        int baseRowTicks = Math.Max(1, _ticksPerRow);
        if (tickSize <= 0.0 || _rangePoints <= 0.0)
            return baseRowTicks;

        double baseRowPoints = tickSize * baseRowTicks;
        if (baseRowPoints <= 0.0)
            return baseRowTicks;

        double desiredRowsAtBase = _rangePoints / baseRowPoints + 1.0;
        if (desiredRowsAtBase <= MaxVisibleLadderRows)
            return baseRowTicks;

        double requiredRowPoints =
            _rangePoints / Math.Max(1, MaxVisibleLadderRows - 1);
        int rowTicks = (int)Math.Ceiling(requiredRowPoints / tickSize);
        rowTicks = Math.Max(baseRowTicks, rowTicks);

        int remainder = rowTicks % baseRowTicks;
        if (remainder != 0)
            rowTicks += baseRowTicks - remainder;

        return Math.Clamp(rowTicks, baseRowTicks, 100_000_000);
    }

    private void ApplyLadderRangeZoom(double tickSize, int rowTicks)
    {
        if (tickSize <= 0.0)
            return;

        double rowPoints = tickSize * Math.Max(1, rowTicks);
        double desiredVisibleRows = _rangePoints / rowPoints + 1.0;
        int visibleRows = (int)Math.Round(desiredVisibleRows);
        visibleRows = Math.Clamp(visibleRows, 3, MaxVisibleLadderRows);

        double viewportHeight = DepthScroll.ActualHeight;
        if (viewportHeight <= 40.0)
            viewportHeight = 430.0;

        double previousRowHeight = _ladderRowHeight > 0.0
            ? _ladderRowHeight : DefaultLadderRowHeight;
        double previousCenterRow = previousRowHeight > 0.0
            ? (DepthScroll.VerticalOffset + viewportHeight * 0.5)
                / previousRowHeight
            : double.NaN;
        // Scale Size is a price span, not a row-height knob. If the user enters
        // 50 and rows are one point apart, about 51 rows fill the viewport:
        // top price minus bottom price is 50 points. Do not cap row height at
        // 24px; small ranges need tall rows to avoid blank dead space.
        double rowHeight = Math.Clamp(
            viewportHeight / Math.Clamp(desiredVisibleRows, 3.0,
                MaxVisibleLadderRows),
            3.0, 180.0);

        int totalRows = Math.Clamp(Math.Max(visibleRows * 5,
                visibleRows + 80),
            visibleRows + 20, MaxGeneratedLadderRows);
        if ((totalRows & 1) == 0)
            ++totalRows;

        bool rowCountChanged = totalRows != _ladderRows;
        bool rowHeightChanged = Math.Abs(rowHeight - _ladderRowHeight) > 0.05;
        if (rowCountChanged)
        {
            _ladderRows = totalRows;
            _ladderRowHeight = rowHeight;
            BuildDepthGrid();
        }
        else if (rowHeightChanged)
        {
            _ladderRowHeight = rowHeight;
            ApplyDepthGridRowHeight();
        }

        if (_ladderInitialized && (rowCountChanged || rowHeightChanged)
            && double.IsFinite(previousCenterRow))
        {
            ScheduleDepthScrollToCenterRow(previousCenterRow);
        }
    }

    private static long FloorToBucket(long tick, int rowTicks)
    {
        if (rowTicks <= 1)
            return tick;
        long rem = tick % rowTicks;
        if (rem < 0)
            rem += rowTicks;
        return tick - rem;
    }

    private static bool TickInBucket(long tick, long bucketTick, int rowTicks)
    {
        if (tick == long.MinValue || tick == long.MaxValue)
            return false;
        return tick >= bucketTick && tick < bucketTick + Math.Max(1, rowTicks);
    }

    private static double SumBucket(Dictionary<long, double> values,
        long bucketTick, int rowTicks)
    {
        double sum = 0.0;
        int width = Math.Max(1, rowTicks);
        for (int i = 0; i < width; ++i)
        {
            if (values.TryGetValue(bucketTick + i, out double value))
                sum += value;
        }
        return sum;
    }

    private static HashSet<long> BucketKeys(Dictionary<long, double> values,
        int rowTicks)
    {
        HashSet<long> buckets = new();
        foreach (long tick in values.Keys)
            buckets.Add(FloorToBucket(tick, rowTicks));
        return buckets;
    }

    private static List<double> MboBucketOrders(
        Dictionary<long, List<double>> values, long bucketTick, int rowTicks)
    {
        List<double> orders = new();
        int width = Math.Max(1, rowTicks);
        for (int i = 0; i < width; ++i)
        {
            if (values.TryGetValue(bucketTick + i,
                    out List<double>? tickOrders))
            {
                orders.AddRange(tickOrders);
            }
        }

        if (orders.Count > 1)
            orders.Sort((left, right) => right.CompareTo(left));
        if (orders.Count > MboTagsPerSide)
            orders.RemoveRange(MboTagsPerSide,
                orders.Count - MboTagsPerSide);
        return orders;
    }

    private static double MaxBucket(Dictionary<long, double> values,
        long bucketTick, int rowTicks)
    {
        double max = 0.0;
        int width = Math.Max(1, rowTicks);
        for (int i = 0; i < width; ++i)
        {
            if (values.TryGetValue(bucketTick + i, out double value)
                && value > max)
            {
                max = value;
            }
        }
        return max;
    }

    private static double AddDepthActivityBuckets(HashSet<long> buckets,
        Dictionary<long, double> values, int rowTicks,
        Func<long, double> rowCenterForTick, double height)
    {
        double maxQty = 0.0;
        foreach (KeyValuePair<long, double> kv in values)
        {
            long bucketTick = FloorToBucket(kv.Key, rowTicks);
            double y = rowCenterForTick(bucketTick);
            if (!double.IsFinite(y) || y < 0.0 || y > height)
                continue;

            buckets.Add(bucketTick);
            maxQty = Math.Max(maxQty, SumBucket(values, bucketTick,
                rowTicks));
        }
        return maxQty;
    }

    private static double HeatQtyWithMbo(double aggregateQty,
        Dictionary<long, double> mboByTick, long bucketTick, int rowTicks)
    {
        double mboMaxQty = SumBucket(mboByTick, bucketTick, rowTicks);
        if (mboMaxQty <= 0.0)
            return aggregateQty;

        return Math.Max(aggregateQty, aggregateQty + mboMaxQty);
    }

    private void EnsurePaintBuffers()
    {
        if (_paintTapeBuckets.Length == _ladderRows
            && _paintBidHighRows.Length == _ladderRows
            && _paintAskHighRows.Length == _ladderRows
            && _paintBidClusterRows.Length == _ladderRows
            && _paintAskClusterRows.Length == _ladderRows)
        {
            return;
        }

        _paintTapeBuckets = new TapeBucket[_ladderRows];
        _paintBidHighRows = new bool[_ladderRows];
        _paintAskHighRows = new bool[_ladderRows];
        _paintBidClusterRows = new bool[_ladderRows];
        _paintAskClusterRows = new bool[_ladderRows];
    }

    private static void MarkHighLiquidityClusters(bool[] highRows,
        bool[] clusterRows, int count)
    {
        int rows = Math.Min(count, Math.Min(highRows.Length,
            clusterRows.Length));
        if (rows <= 0)
            return;

        Array.Clear(clusterRows, 0, rows);
        for (int row = 0; row < rows; ++row)
        {
            if (!highRows[row])
                continue;

            int clusterStart = row;
            int clusterEnd = row;
            int scan = row;
            while (scan + 1 < rows)
            {
                int nextHigh = -1;
                int maxNext = Math.Min(rows - 1, scan + 2);
                for (int candidate = scan + 1; candidate <= maxNext;
                    ++candidate)
                {
                    if (highRows[candidate])
                    {
                        nextHigh = candidate;
                        break;
                    }
                }

                if (nextHigh < 0)
                    break;

                clusterEnd = nextHigh;
                scan = nextHigh;
            }

            if (clusterEnd > clusterStart)
            {
                for (int mark = clusterStart; mark <= clusterEnd; ++mark)
                    clusterRows[mark] = true;
            }

            row = Math.Max(row, clusterEnd);
        }
    }

    private static Thickness LiquidityClusterBorder(int row, bool[] clusterRows)
    {
        bool above = row > 0 && clusterRows[row - 1];
        bool below = row + 1 < clusterRows.Length && clusterRows[row + 1];
        return new Thickness(2, above ? 0 : 2, 2, below ? 0 : 2);
    }

    private TapeReadResult ReadTapeSnapshot(double fallbackTickSize,
        string bookSymbol)
    {
        OpenTapeMemoryIfNeeded();
        if (_tapeAccessor == null)
            return TapeReadResult.Fallback;

        uint seq1 = _tapeAccessor.ReadUInt32(4);
        if ((seq1 & 1u) != 0)
            return TapeReadResult.KeepLast;

        int layout = _tapeAccessor.ReadInt32(0);
        int enabled = _tapeAccessor.ReadInt32(8);
        long updateMs = _tapeAccessor.ReadInt64(24);
        string tapeSymbol = ReadAscii(_tapeAccessor, 32, 32);
        double tapeTickSize = _tapeAccessor.ReadDouble(64);
        int count = Math.Clamp(_tapeAccessor.ReadInt32(96), 0,
            TapeTradeCount);
        uint newestSequence = _tapeAccessor.ReadUInt32(100);

        long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - updateMs;
        if (layout != TapeLayoutVersion)
        {
            CloseTapeMemory();
            return TapeReadResult.Fallback;
        }
        if (enabled == 0 || ageMs > 2500)
        {
            _tapeByTick.Clear();
            _recentTapeByTick.Clear();
            _lastTapeCount = 0;
            _lastTapeHeaderCount = -1;
            _lastTapeSequence = 0;
            _pendingRunningDeltaByTick.Clear();
            return TapeReadResult.Fallback;
        }
        if (!string.IsNullOrWhiteSpace(bookSymbol)
            && (string.IsNullOrWhiteSpace(tapeSymbol)
                || !SymbolsLikelyMatch(tapeSymbol, bookSymbol)))
        {
            _lastTapeHeaderCount = -1;
            _lastTapeSequence = 0;
            _recentTapeByTick.Clear();
            _tapeByTick.Clear();
            _runningDeltaByTick.Clear();
            _pendingRunningDeltaByTick.Clear();
            ClearRunningDeltaTotals();
            _lastRunningDeltaTapeSequence = 0;
            return TapeReadResult.Fallback;
        }

        double tickSize = tapeTickSize > 0.0 ? tapeTickSize
            : (fallbackTickSize > 0.0 ? fallbackTickSize : 0.25);
        if (_lastTapeSequence != 0 && newestSequence < _lastTapeSequence)
        {
            _pendingRunningDeltaByTick.Clear();
            _recentTapeByTick.Clear();
            _tapeByTick.Clear();
            ClearRunningDeltaTotals();
            _lastRunningDeltaTapeSequence = newestSequence;
        }
        // The producer may refresh the header without rewriting trade slots.
        // Count plus newest sequence is the payload identity, so reuse the
        // last parsed buckets when both are unchanged.
        if (count == _lastTapeHeaderCount
            && newestSequence == _lastTapeSequence)
        {
            uint unchangedSeq2 = _tapeAccessor.ReadUInt32(4);
            if (seq1 != unchangedSeq2 || (unchangedSeq2 & 1u) != 0)
                return TapeReadResult.KeepLast;

            _lastTapeUnixMs = updateMs;
            if (_runningDeltaResetPending)
            {
                _runningDeltaByTick.Clear();
                _pendingRunningDeltaByTick.Clear();
                ClearRunningDeltaTotals();
                _lastRunningDeltaTapeSequence = newestSequence;
                _runningDeltaResetPending = false;
            }
            if (count == 0)
            {
                RebuildTapeDisplayBuckets(TapeRenderNowMs());
            }
            else
            {
                RebuildTapeDisplayBuckets(TapeRenderNowMs());
            }
            return TapeReadResult.Fresh;
        }

        _nextTapeByTick.Clear();
        _pendingRunningDeltaByTick.Clear();
        long latestDateTimeMs = 0;
        int accepted = 0;
        bool resetRunningDelta = _runningDeltaResetPending;
        bool seedRunningDelta = !resetRunningDelta
            && _lastRunningDeltaTapeSequence == 0
            && _runningDeltaByTick.Count == 0;
        uint maxRunningDeltaSequence = _lastRunningDeltaTapeSequence;
        double pendingRunningDeltaBuyVolume = 0.0;
        double pendingRunningDeltaSellVolume = 0.0;
        for (int i = 0; i < count; ++i)
        {
            long offset = TapeHeaderSize + i * TapeTradeSlotSize;
            uint sequence = _tapeAccessor.ReadUInt32(offset + 0);
            int side = _tapeAccessor.ReadInt32(offset + 4);
            double price = _tapeAccessor.ReadDouble(offset + 8);
            double volume = _tapeAccessor.ReadDouble(offset + 16);
            long dateTimeMs = _tapeAccessor.ReadInt64(offset + 24);
            uint numberOfTrades = _tapeAccessor.ReadUInt32(offset + 32);
            int unbundled = _tapeAccessor.ReadInt32(offset + 36);
            if (sequence == 0 || side == 0 || price <= 0.0
                || volume <= 0.0)
            {
                continue;
            }

            long tick = PriceToTick(price, tickSize);
            AddPriceActionTapePrint(sequence, side, price, volume, dateTimeMs,
                numberOfTrades, unbundled);
            AppendWpfTapeAudit("READ", sequence, side, price, volume,
                dateTimeMs, numberOfTrades, unbundled, tick, double.NaN,
                double.NaN, false, accepted);
            AccumulateTapeBucket(_nextTapeByTick, tick, side, volume,
                dateTimeMs, sequence);
            if (_lastTapeSequence == 0 || sequence > _lastTapeSequence)
            {
                AccumulateTapeBucket(_recentTapeByTick, tick, side, volume,
                    dateTimeMs, sequence);
            }
            if (!seedRunningDelta
                && !resetRunningDelta
                && sequence > _lastRunningDeltaTapeSequence)
            {
                _pendingRunningDeltaByTick.TryGetValue(tick,
                    out double deltaChange);
                deltaChange += side > 0 ? volume : -volume;
                _pendingRunningDeltaByTick[tick] = deltaChange;
                if (side > 0)
                    pendingRunningDeltaBuyVolume += volume;
                else
                    pendingRunningDeltaSellVolume += volume;
                if (sequence > maxRunningDeltaSequence)
                    maxRunningDeltaSequence = sequence;
            }
            if (dateTimeMs > latestDateTimeMs)
                latestDateTimeMs = dateTimeMs;
            ++accepted;
        }

        uint seq2 = _tapeAccessor.ReadUInt32(4);
        if (seq1 != seq2 || (seq2 & 1u) != 0)
        {
            return TapeReadResult.KeepLast;
        }

        foreach (KeyValuePair<long, double> kv in _pendingRunningDeltaByTick)
        {
            _runningDeltaByTick.TryGetValue(kv.Key, out double delta);
            delta += kv.Value;
            if (Math.Abs(delta) < 0.000001)
                _runningDeltaByTick.Remove(kv.Key);
            else
                _runningDeltaByTick[kv.Key] = delta;
        }
        _runningDeltaBuyVolume += pendingRunningDeltaBuyVolume;
        _runningDeltaSellVolume += pendingRunningDeltaSellVolume;
        _lastTapeUnixMs = updateMs;
        _latestTapeDateTimeMs = latestDateTimeMs;
        _lastTapeHeaderCount = count;
        _lastTapeSequence = newestSequence;
        RebuildTapeDisplayBuckets(TapeRenderNowMs());
        _lastRunningDeltaTapeSequence = (seedRunningDelta || resetRunningDelta)
            ? newestSequence : maxRunningDeltaSequence;
        if (resetRunningDelta)
            _runningDeltaResetPending = false;
        RebuildPriceActionBars();
        return TapeReadResult.Fresh;
    }

    private void RebuildTapeDisplayBuckets(long renderNowMs)
    {
        PruneRecentTapeBuckets(renderNowMs);
        _tapeByTick.Clear();
        foreach (KeyValuePair<long, TapeBucket> kv in _recentTapeByTick)
            _tapeByTick[kv.Key] = kv.Value;
        _lastTapeCount = _tapeByTick.Count;
    }

    private void PruneRecentTapeBuckets(long renderNowMs)
    {
        if (_recentTapeByTick.Count == 0)
            return;

        List<long>? staleTicks = null;
        foreach (KeyValuePair<long, TapeBucket> kv in _recentTapeByTick)
        {
            TapeBucket bucket = kv.Value;
            bool buyExpired = bucket.LastBuyDateTimeMs <= 0
                || RecentAgeMs(renderNowMs, bucket.LastBuyDateTimeMs)
                    >= RecentCellLifetimeMs;
            bool sellExpired = bucket.LastSellDateTimeMs <= 0
                || RecentAgeMs(renderNowMs, bucket.LastSellDateTimeMs)
                    >= RecentCellLifetimeMs;
            if (buyExpired && sellExpired)
            {
                staleTicks ??= new List<long>();
                staleTicks.Add(kv.Key);
            }
        }

        if (staleTicks == null)
            return;
        foreach (long tick in staleTicks)
            _recentTapeByTick.Remove(tick);
    }

    private Dictionary<long, TapeBucket> BuildTapeBucketsFromRecent(
        Dictionary<long, double> recentBidByTick,
        Dictionary<long, double> recentAskByTick)
    {
        _tapeByTick.Clear();
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        uint syntheticSequence = 0;
        foreach (KeyValuePair<long, double> kv in recentBidByTick)
            AccumulateTapeBucket(_tapeByTick, kv.Key, -1, kv.Value, nowMs,
                ++syntheticSequence);
        foreach (KeyValuePair<long, double> kv in recentAskByTick)
            AccumulateTapeBucket(_tapeByTick, kv.Key, 1, kv.Value, nowMs,
                ++syntheticSequence);
        _latestTapeDateTimeMs = nowMs;
        _lastTapeUnixMs = 0;
        _lastTapeCount = _tapeByTick.Count;
        return _tapeByTick;
    }

    private void AddPriceActionTapePrint(uint sequence, int side,
        double price, double volume, long dateTimeMs, uint numberOfTrades,
        int unbundled)
    {
        if (sequence == 0 || side == 0 || price <= 0.0 || volume <= 0.0
            || dateTimeMs <= 0)
        {
            return;
        }

        _priceActionTapeBySequence[sequence] = new TapePrint(sequence, side,
            price, volume, dateTimeMs, numberOfTrades, unbundled);
    }

    private void RebuildPriceActionBars()
    {
        _priceActionBars.Clear();
        if (_priceActionTapeBySequence.Count == 0)
            return;

        long newestMs = 0;
        foreach (TapePrint print in _priceActionTapeBySequence.Values)
            if (print.DateTimeMs > newestMs)
                newestMs = print.DateTimeMs;

        if (newestMs <= 0)
            return;

        long cutoffMs = newestMs - PriceActionHistoryMs;
        uint[] staleSequences = _priceActionTapeBySequence
            .Where(kv => kv.Value.DateTimeMs < cutoffMs)
            .Select(kv => kv.Key)
            .ToArray();
        foreach (uint sequence in staleSequences)
            _priceActionTapeBySequence.Remove(sequence);

        _priceActionRawPrintScratch.Clear();
        _priceActionRawPrintScratch.AddRange(_priceActionTapeBySequence.Values);
        _priceActionRawPrintScratch.Sort((a, b) =>
        {
            int byTime = a.DateTimeMs.CompareTo(b.DateTimeMs);
            return byTime != 0 ? byTime : a.Sequence.CompareTo(b.Sequence);
        });
        RebuildCombinedPriceActionPrints();

        long bucketMs = PriceActionBarSeconds * 1000L;
        foreach (TapePrint print in _priceActionPrintScratch)
        {
            long startMs = (print.DateTimeMs / bucketMs) * bucketMs;
            if (_priceActionBars.Count == 0
                || _priceActionBars[^1].StartMs != startMs)
            {
                _priceActionBars.Add(new FiveSecondBar
                {
                    StartMs = startMs,
                    Open = print.Price,
                    High = print.Price,
                    Low = print.Price,
                    Close = print.Price
                });
            }

            FiveSecondBar bar = _priceActionBars[^1];
            bar.High = Math.Max(bar.High, print.Price);
            bar.Low = Math.Min(bar.Low, print.Price);
            bar.Close = print.Price;
            if (print.Side > 0)
                bar.BuyVolume += print.Volume;
            else
                bar.SellVolume += print.Volume;
            ++bar.PrintCount;
            _priceActionBars[^1] = bar;
        }

        if (_priceActionBars.Count > PriceActionMaxBars)
            _priceActionBars.RemoveRange(0,
                _priceActionBars.Count - PriceActionMaxBars);
    }

    private void RebuildCombinedPriceActionPrints()
    {
        _priceActionPrintScratch.Clear();
        PriceActionCombineState state = new();
        foreach (TapePrint print in _priceActionRawPrintScratch)
            ProcessExchangeSummaryPrint(ref state, print);
        FlushOriginalSummary(ref state);
    }

    private void ProcessExchangeSummaryPrint(ref PriceActionCombineState state,
        TapePrint print)
    {
        const int firstSubTrade = 1;
        const int lastSubTrade = 2;

        if (print.Unbundled == firstSubTrade)
        {
            FlushOriginalSummary(ref state);
            state.OriginalSummary = NormalizeTapeTradeCount(print);
            state.OriginalSummaryActive = true;
            return;
        }

        if (print.Unbundled == lastSubTrade)
        {
            if (state.OriginalSummaryActive
                && CanMergeExchangeSummary(state.OriginalSummary, print))
            {
                state.OriginalSummary =
                    MergePriceActionPrints(state.OriginalSummary, print);
                _priceActionPrintScratch.Add(state.OriginalSummary);
                state.OriginalSummaryActive = false;
                return;
            }

            FlushOriginalSummary(ref state);
            _priceActionPrintScratch.Add(NormalizeTapeTradeCount(print));
            return;
        }

        if (state.OriginalSummaryActive)
        {
            if (CanMergeExchangeSummary(state.OriginalSummary, print))
            {
                state.OriginalSummary =
                    MergePriceActionPrints(state.OriginalSummary, print);
                return;
            }

            FlushOriginalSummary(ref state);
        }

        _priceActionPrintScratch.Add(NormalizeTapeTradeCount(print));
    }

    private void FlushOriginalSummary(ref PriceActionCombineState state)
    {
        if (!state.OriginalSummaryActive)
            return;

        _priceActionPrintScratch.Add(state.OriginalSummary);
        state.OriginalSummaryActive = false;
    }

    private static bool CanMergeExchangeSummary(TapePrint prior,
        TapePrint print)
    {
        return prior.Side == print.Side
            && Math.Abs(prior.Price - print.Price) < 0.0000001;
    }

    private static TapePrint NormalizeTapeTradeCount(TapePrint print)
    {
        return print.NumberOfTrades > 0
            ? print
            : new TapePrint(print.Sequence, print.Side, print.Price,
                print.Volume, print.DateTimeMs, 1, print.Unbundled);
    }

    private static TapePrint MergePriceActionPrints(TapePrint prior,
        TapePrint print)
    {
        print = NormalizeTapeTradeCount(print);
        prior = NormalizeTapeTradeCount(prior);
        double volume = prior.Volume + print.Volume;
        double price = volume > 0.0
            ? (prior.Price * prior.Volume + print.Price * print.Volume) / volume
            : print.Price;
        uint trades = prior.NumberOfTrades + print.NumberOfTrades;
        return new TapePrint(print.Sequence, print.Side, price, volume,
            print.DateTimeMs, trades, print.Unbundled);
    }

    private static void AccumulateTapeBucket(
        Dictionary<long, TapeBucket> target, long tick, int side,
        double volume, long dateTimeMs, uint sequence)
    {
        if (volume <= 0.0 || side == 0)
            return;

        target.TryGetValue(tick, out TapeBucket bucket);
        if (side > 0)
        {
            bucket.BuyVolume += volume;
            if (dateTimeMs > bucket.LastBuyDateTimeMs
                || (dateTimeMs == bucket.LastBuyDateTimeMs
                    && sequence > bucket.LastBuySequence))
            {
                bucket.LastBuyDateTimeMs = dateTimeMs;
                bucket.LastBuySequence = sequence;
            }
        }
        else
        {
            bucket.SellVolume += volume;
            if (dateTimeMs > bucket.LastSellDateTimeMs
                || (dateTimeMs == bucket.LastSellDateTimeMs
                    && sequence > bucket.LastSellSequence))
            {
                bucket.LastSellDateTimeMs = dateTimeMs;
                bucket.LastSellSequence = sequence;
            }
        }
        ++bucket.PrintCount;
        if (dateTimeMs > bucket.LastDateTimeMs
            || (dateTimeMs == bucket.LastDateTimeMs
                && sequence > bucket.LastSequence))
        {
            bucket.LastDateTimeMs = dateTimeMs;
            bucket.LastSequence = sequence;
            bucket.LastSide = side > 0 ? 1 : -1;
            bucket.LastVolume = volume;
        }
        target[tick] = bucket;
    }

    private static TapeBucket SumTapeBucket(
        Dictionary<long, TapeBucket> values, long bucketTick, int rowTicks)
    {
        TapeBucket sum = new();
        int width = Math.Max(1, rowTicks);
        for (int i = 0; i < width; ++i)
        {
            if (!values.TryGetValue(bucketTick + i, out TapeBucket b))
                continue;

            sum.BuyVolume += b.BuyVolume;
            sum.SellVolume += b.SellVolume;
            sum.PrintCount += b.PrintCount;
            if (b.LastBuyDateTimeMs > sum.LastBuyDateTimeMs
                || (b.LastBuyDateTimeMs == sum.LastBuyDateTimeMs
                    && b.LastBuySequence > sum.LastBuySequence))
            {
                sum.LastBuyDateTimeMs = b.LastBuyDateTimeMs;
                sum.LastBuySequence = b.LastBuySequence;
            }
            if (b.LastSellDateTimeMs > sum.LastSellDateTimeMs
                || (b.LastSellDateTimeMs == sum.LastSellDateTimeMs
                    && b.LastSellSequence > sum.LastSellSequence))
            {
                sum.LastSellDateTimeMs = b.LastSellDateTimeMs;
                sum.LastSellSequence = b.LastSellSequence;
            }
            if (b.LastDateTimeMs > sum.LastDateTimeMs
                || (b.LastDateTimeMs == sum.LastDateTimeMs
                    && b.LastSequence > sum.LastSequence))
            {
                sum.LastDateTimeMs = b.LastDateTimeMs;
                sum.LastSequence = b.LastSequence;
                sum.LastSide = b.LastSide;
                sum.LastVolume = b.LastVolume;
            }
        }
        return sum;
    }

    private static string BidShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 3 + (int)Math.Round(33.0 * ratio);
        int g = 22 + (int)Math.Round(165.0 * ratio);
        int b = 37 + (int)Math.Round(218.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string AskShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 38 + (int)Math.Round(217.0 * ratio);
        int g = 4 + (int)Math.Round(28.0 * ratio);
        int b = 7 + (int)Math.Round(33.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string BidStackShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 0 + (int)Math.Round(35.0 * ratio);
        int g = 120 + (int)Math.Round(135.0 * ratio);
        int b = 20 + (int)Math.Round(80.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string AskStackShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 150 + (int)Math.Round(105.0 * ratio);
        int g = 32 + (int)Math.Round(72.0 * ratio);
        int b = 70 + (int)Math.Round(120.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string BidPullShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 100 + (int)Math.Round(155.0 * ratio);
        int g = 62 + (int)Math.Round(116.0 * ratio);
        int b = 0 + (int)Math.Round(28.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string AskPullShade(double qty, double maxVisibleQty)
    {
        double ratio = maxVisibleQty > 0.0
            ? Math.Clamp(qty / maxVisibleQty, 0.0, 1.0) : 0.0;
        int r = 0 + (int)Math.Round(54.0 * ratio);
        int g = 96 + (int)Math.Round(130.0 * ratio);
        int b = 125 + (int)Math.Round(130.0 * ratio);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string RecentBidShade(double qty, long ageMs,
        double scaleMaxQty)
    {
        double intensity = RecentFadeIntensity(qty, ageMs, scaleMaxQty);
        int r = 72 + (int)Math.Round(183.0 * intensity);
        int g = 8 + (int)Math.Round(58.0 * intensity);
        int b = 12 + (int)Math.Round(58.0 * intensity);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string RecentAskShade(double qty, long ageMs,
        double scaleMaxQty)
    {
        double intensity = RecentFadeIntensity(qty, ageMs, scaleMaxQty);
        int r = 4 + (int)Math.Round(18.0 * intensity);
        int g = 68 + (int)Math.Round(187.0 * intensity);
        int b = 38 + (int)Math.Round(76.0 * intensity);
        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string RecentBidTextShade(long ageMs)
    {
        double fresh = RecentFadeBand(ageMs);
        int r = 132 + (int)Math.Round(123.0 * fresh);
        int g = 40 + (int)Math.Round(181.0 * fresh);
        int b = 48 + (int)Math.Round(178.0 * fresh);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private static string RecentAskTextShade(long ageMs)
    {
        double fresh = RecentFadeBand(ageMs);
        int r = 42 + (int)Math.Round(174.0 * fresh);
        int g = 112 + (int)Math.Round(143.0 * fresh);
        int b = 80 + (int)Math.Round(160.0 * fresh);
        return $"#{r:X2}{g:X2}{b:X2}";
    }

    private static double RecentFadeIntensity(double qty, long ageMs,
        double scaleMaxQty)
    {
        double fresh = RecentFadeBand(ageMs);
        double size = scaleMaxQty > 0.0
            ? Math.Clamp(qty / scaleMaxQty, 0.0, 1.0) : 0.0;
        return Math.Clamp(0.14 + fresh * 0.62 + size * 0.24,
            0.14, 1.0);
    }

    private static double RecentFadeBand(long ageMs)
    {
        if (ageMs < 0 || ageMs >= RecentCellLifetimeMs)
            return 0.0;

        int band = Math.Clamp((int)(ageMs / RecentCellFadeBandMs),
            0, RecentCellFadeBands - 1);
        return (RecentCellFadeBands - band) / (double)RecentCellFadeBands;
    }

    private static long RecentAgeMs(long renderNowMs, long dateTimeMs)
    {
        if (dateTimeMs <= 0)
            return long.MaxValue;
        return renderNowMs > dateTimeMs ? renderNowMs - dateTimeMs : 0;
    }

    private static long SmartRecentAgeMs(long renderNowMs, long dateTimeMs,
        double nativeRecentQty)
    {
        if (dateTimeMs > 0)
            return RecentAgeMs(renderNowMs, dateTimeMs);

        return nativeRecentQty > 0.0 ? 0 : long.MaxValue;
    }

    private void RenderMarketStatsPanel(IReadOnlyList<MarketStatsRow>? rows,
        long topTick, int rowTicks, double tickSize, double currentPrice)
    {
        foreach (Canvas canvas in _marketStatsOverlayCanvases.Values)
            canvas.Children.Clear();
        if (_marketStatsOverlayCanvases.Count == 0)
            return;

        if (rows == null || rows.Count == 0 || tickSize <= 0.0
            || rowTicks <= 0 || _ladderRows <= 0)
            return;

        double height = Math.Max(1.0, _ladderRows * _ladderRowHeight);
        double rowPrice = Math.Max(tickSize, tickSize * rowTicks);
        double topPrice = topTick * tickSize;
        double RawPriceToY(double price)
        {
            return ((topPrice - price) / rowPrice) * _ladderRowHeight
                + _ladderRowHeight * 0.5;
        }
        double PriceToY(double price) => Math.Clamp(RawPriceToY(price),
            0.0, height);
        bool IsVisibleY(double y, double pad = 2.0) =>
            y >= -pad && y <= height + pad;

        foreach (MarketStatsRow row in rows)
        {
            if (!row.IsFresh || row.CurrentOpen <= 0.0
                || !double.IsFinite(row.CurrentOpen))
            {
                continue;
            }

            DomColumnId columnId =
                MarketStatsColumnIdForSeconds(row.SourceSeconds);
            if (!_marketStatsOverlayCanvases.TryGetValue(columnId,
                    out Canvas? canvas))
            {
                continue;
            }

            double width = Math.Max(1.0, DomColumnWidth(columnId));
            canvas.Width = width;
            canvas.Height = height;

            double laneGap = width <= 52.0 ? 2.0 : 4.0;
            double x = laneGap;
            double laneWidth = Math.Max(18.0, width - laneGap * 2.0);
            bool narrow = width < 54.0;
            double open = row.CurrentOpen;
            double markerPrice = currentPrice > 0.0
                && double.IsFinite(currentPrice)
                ? currentPrice : row.CurrentOpen;
            double rangeMean = PositiveOr(row.RangeMean, tickSize * rowTicks);
            double middle = RangeToOpenProjection(
                PositiveOr(row.RangeMiddle, rangeMean));
            double top10 = RangeToOpenProjection(
                PositiveOr(row.RangeTop10, row.RangePlus1));
            double top5 = RangeToOpenProjection(
                PositiveOr(row.RangeTop5, row.RangePlus2));
            double top3 = RangeToOpenProjection(
                PositiveOr(row.RangeTop3, row.RangePlus2));
            double minDistance = Math.Max(rowPrice, tickSize);
            if (top10 <= 0.0)
                top10 = Math.Max(minDistance, rangeMean * 0.5);
            if (top5 <= top10)
                top5 = top10 * 1.18;
            if (top3 <= top5)
                top3 = top5 * 1.14;
            if (middle <= 0.0)
                middle = Math.Min(top10 * 0.62, top10 - minDistance);
            if (middle >= top10)
                middle = Math.Max(minDistance, top10 * 0.72);

            double openY = PriceToY(open);
            double currentY = PriceToY(markerPrice);
            double stripWidth = Math.Max(8.0, laneWidth * 0.50);
            double stripX = x + (laneWidth - stripWidth) * 0.5;
            List<double> laneLabelYs = new();

            void AddBand(double nearDistance, double farDistance,
                bool upside, string color, double opacity)
            {
                if (nearDistance <= 0.0 || farDistance <= nearDistance)
                    return;
                double yNear = PriceToY(upside
                    ? open + nearDistance : open - nearDistance);
                double yFar = PriceToY(upside
                    ? open + farDistance : open - farDistance);
                if (Math.Abs(yFar - yNear) < 1.0)
                    return;
                AddMarketStatsRect(canvas, x, yNear, laneWidth, yFar,
                    color, opacity);
            }

            bool TryAddLaneTag(string text, double centerY, string bgColor,
                double bgOpacity, string fgColor, double fontSize = 8.5)
            {
                double tagHeight = Math.Max(11.0, fontSize + 4.0);
                if (!IsVisibleY(centerY, tagHeight))
                    return false;
                double tagY = Math.Clamp(centerY - tagHeight * 0.5,
                    1.0, Math.Max(1.0, height - tagHeight - 1.0));
                foreach (double usedY in laneLabelYs)
                {
                    if (Math.Abs(tagY - usedY) < tagHeight + 1.0)
                        return false;
                }
                laneLabelYs.Add(tagY);
                AddMarketStatsLabel(canvas, text, x + 1.0, tagY,
                    laneWidth - 2.0, tagHeight, fontSize, bgColor,
                    bgOpacity, fgColor, FontWeights.Black,
                    TextAlignment.Center);
                return true;
            }

            void AddSymmetricLevel(double distance, string label,
                string color, double thickness, double opacity)
            {
                if (distance <= 0.0)
                    return;
                double rawUp = RawPriceToY(open + distance);
                double rawDown = RawPriceToY(open - distance);
                if (IsVisibleY(rawUp))
                {
                    AddMarketStatsLine(canvas, x, x + laneWidth,
                        Math.Clamp(rawUp, 0.0, height),
                        color, thickness, opacity);
                }
                if (IsVisibleY(rawDown))
                {
                    AddMarketStatsLine(canvas, x, x + laneWidth,
                        Math.Clamp(rawDown, 0.0, height),
                        color, thickness, opacity);
                }
                TryAddLaneTag(label, rawUp, "#05070A", 0.70, "#FFFFFF");
                TryAddLaneTag(label, rawDown, "#05070A", 0.70, "#FFFFFF");
            }

            AddMarketStatsLabel(canvas, row.Label, x + 1.0, 2.0,
                laneWidth - 2.0, 12.0, narrow ? 7.5 : 8.0, "#05070A", 0.78,
                "#E6EDF5", FontWeights.Black, TextAlignment.Center);

            AddBand(top10, top5, true, "#23912D", 0.30);
            AddBand(top5, top3, true, "#28E63C", 0.34);
            AddBand(top10, top5, false, "#AA1E1E", 0.30);
            AddBand(top5, top3, false, "#FA2323", 0.34);

            double fifty = top10 * 0.5;
            double halfBand = Math.Max(minDistance * 0.5, top10 * 0.05);
            AddBand(Math.Max(0.0, fifty - halfBand),
                fifty + halfBand, true, "#808080", 0.24);
            AddBand(Math.Max(0.0, fifty - halfBand),
                fifty + halfBand, false, "#808080", 0.24);

            string moveColor = markerPrice >= open ? "#008000" : "#800000";
            AddMarketStatsRect(canvas, stripX, openY, stripWidth, currentY,
                moveColor, 0.92);

            AddSymmetricLevel(middle, narrow ? "M" : "MID", "#C0C0C0",
                1.0, 0.62);
            TryAddLaneTag("50%", RawPriceToY(open + fifty),
                "#4A4E55", 0.72, "#FFFFFF");
            TryAddLaneTag("50%", RawPriceToY(open - fifty),
                "#4A4E55", 0.72, "#FFFFFF");
            AddSymmetricLevel(top10, "T10", "#9CA3AF", 1.0, 0.70);
            AddSymmetricLevel(top5, "T5", "#0F1318", 0.7, 0.35);
            AddSymmetricLevel(top3, "T3", "#0F1318", 0.7, 0.35);

            if (IsVisibleY(RawPriceToY(open)))
            {
                AddMarketStatsLine(canvas, x, x + laneWidth, openY,
                    "#C8C8C8", 1.0, 0.88);
            }
            if (IsVisibleY(RawPriceToY(markerPrice)))
            {
                AddMarketStatsLine(canvas, x, x + laneWidth, currentY,
                    "#FFFFFF", 1.5, 0.95);
            }

            string openColor = markerPrice >= open ? "#00C800" : "#DC0000";
            TryAddLaneTag(row.Label, RawPriceToY(open), openColor, 0.92,
                "#000000", 11.0);

            double move = markerPrice - open;
            double pct = top10 > 0.0 ? Math.Abs(move) / top10 * 100.0 : 0.0;
            pct = Math.Clamp(pct, 0.0, 999.0);
            if (pct >= 5.0)
            {
                TryAddLaneTag($"{pct:0}%", RawPriceToY(markerPrice),
                    moveColor, 0.96, "#FFFFFF", 10.5);
            }
        }
    }

    private static double PositiveOr(double value, double fallback)
    {
        return double.IsFinite(value) && value > 0.0
            ? value : Math.Max(0.0, fallback);
    }

    private static double RangeToOpenProjection(double rangeValue)
    {
        return double.IsFinite(rangeValue) && rangeValue > 0.0
            ? rangeValue * 0.50 : 0.0;
    }

    private void AddMarketStatsRect(Canvas canvas, double x, double y1,
        double width, double y2, string color, double opacity)
    {
        double top = Math.Min(y1, y2);
        double height = Math.Max(2.0, Math.Abs(y2 - y1));
        Rectangle rect = new()
        {
            Width = Math.Max(1.0, width),
            Height = height,
            Fill = BrushFor(color),
            Opacity = opacity,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(rect, x);
        Canvas.SetTop(rect, top);
        canvas.Children.Add(rect);
    }

    private void AddMarketStatsLine(Canvas canvas, double x1, double x2,
        double y, string color, double thickness, double opacity)
    {
        Line line = new()
        {
            X1 = x1,
            X2 = x2,
            Y1 = y,
            Y2 = y,
            Stroke = BrushFor(color),
            StrokeThickness = thickness,
            Opacity = opacity,
            IsHitTestVisible = false,
            SnapsToDevicePixels = true
        };
        canvas.Children.Add(line);
    }

    private void AddMarketStatsText(Canvas canvas, string text, double x,
        double y, double width, double height, double fontSize, string color,
        FontWeight weight, TextAlignment alignment)
    {
        TextBlock block = new()
        {
            Text = text,
            Foreground = BrushFor(color),
            FontWeight = weight,
            FontSize = fontSize,
            TextAlignment = alignment,
            Width = Math.Max(1.0, width),
            Height = Math.Max(1.0, height),
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(block, x);
        Canvas.SetTop(block, y);
        canvas.Children.Add(block);
    }

    private void AddMarketStatsLabel(Canvas canvas, string text, double x,
        double y, double width, double height, double fontSize,
        string backgroundColor, double backgroundOpacity,
        string foregroundColor, FontWeight weight, TextAlignment alignment)
    {
        AddMarketStatsRect(canvas, x, y, width, y + height,
            backgroundColor, backgroundOpacity);
        AddMarketStatsText(canvas, text, x + 1.0, y + 0.5,
            width - 2.0, height, fontSize, foregroundColor,
            weight, alignment);
    }

    private long TapeRenderNowMs()
    {
        if (_latestTapeDateTimeMs <= 0)
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (_lastTapeUnixMs <= 0)
            return _latestTapeDateTimeMs;

        long elapsedMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            - _lastTapeUnixMs;
        if (elapsedMs < 0)
            elapsedMs = 0;
        return _latestTapeDateTimeMs + elapsedMs;
    }

    private static string FormatTapeVolume(double volume)
    {
        if (volume >= 10000.0)
            return $"{volume / 1000.0:0}k";
        if (volume >= 1000.0)
            return $"{volume / 1000.0:0.#}k";
        return volume.ToString("0");
    }

    private static string FormatMarketStatsRow(MarketStatsRow row)
    {
        string delta = Math.Abs(row.NetDeltaMean) >= 1000.0
            ? $"{row.NetDeltaMean / 1000.0:+0.#k;-0.#k;0}"
            : row.NetDeltaMean.ToString("+0;-0;0");
        string buys = row.BuyingMean >= 1000.0
            ? $"{row.BuyingMean / 1000.0:0.#}k"
            : row.BuyingMean.ToString("0");
        string sells = row.SellingMean >= 1000.0
            ? $"{row.SellingMean / 1000.0:0.#}k"
            : row.SellingMean.ToString("0");
        return $"{row.Label}  R{row.RangeMean:0.#}  D{delta}  B{buys}/S{sells}";
    }

    private static string MarketStatsCellShade(MarketStatsRow row)
    {
        if (!row.IsFresh)
            return "#0B0D10";
        if (row.NetDeltaMean > 0.5)
            return "#062016";
        if (row.NetDeltaMean < -0.5)
            return "#24080B";
        return "#10151C";
    }

    private static string MarketStatsTextShade(MarketStatsRow row)
    {
        if (!row.IsFresh)
            return "#596170";
        if (row.NetDeltaMean > 0.5)
            return "#B6FFE0";
        if (row.NetDeltaMean < -0.5)
            return "#FFD0D6";
        return "#D3DBE6";
    }

    private static string TapeShade(TapeBucket bucket, long renderNowMs)
    {
        long ageMs = renderNowMs > bucket.LastDateTimeMs
            ? renderNowMs - bucket.LastDateTimeMs : 0;
        double fresh = 1.0 - Math.Clamp(ageMs / 15000.0, 0.0, 1.0);
        double size = Math.Clamp(bucket.LastVolume / 30.0, 0.0, 1.0);
        double intensity = Math.Clamp(0.20 + fresh * 0.62 + size * 0.18,
            0.20, 1.0);
        int tier = Math.Clamp((int)Math.Round(intensity * 7.0), 1, 7);
        intensity = tier / 7.0;

        int r;
        int g;
        int b;
        if (bucket.LastSide > 0)
        {
            r = 8;
            g = 72 + (int)Math.Round(170.0 * intensity);
            b = 46 + (int)Math.Round(80.0 * intensity);
        }
        else
        {
            r = 110 + (int)Math.Round(135.0 * intensity);
            g = 22 + (int)Math.Round(50.0 * intensity);
            b = 34 + (int)Math.Round(58.0 * intensity);
        }

        return $"#{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }

    private static string DeltaRgb(double delta, double maxAbsDelta)
    {
        if (Math.Abs(delta) < 0.5 || maxAbsDelta <= 0.0)
            return "#FFFFFF";

        double pct = Math.Clamp(Math.Abs(delta) / maxAbsDelta, 0.0, 1.0);
        int channel = 50 + (int)Math.Round(pct * 205.0);
        channel = Math.Clamp(channel, 50, 255);
        return delta >= 0.0
            ? $"#00{channel:X2}00"
            : $"#{channel:X2}0000";
    }

    private static Thickness DeltaProfileMargin(double delta,
        double maxAbsDelta, double columnWidth)
    {
        columnWidth = Math.Max(1.0, columnWidth);
        if (Math.Abs(delta) < 0.5 || maxAbsDelta <= 0.0)
            return new Thickness(columnWidth, 0, 0, 0);

        double pct = Math.Clamp(Math.Abs(delta) / maxAbsDelta, 0.08, 1.0);
        double hidden = columnWidth * (1.0 - pct);
        return new Thickness(hidden, 0, 0, 0);
    }

    private static Thickness TapeProfileMargin(TapeBucket bucket,
        double maxActivity, double columnWidth)
    {
        double activity = bucket.BuyVolume + bucket.SellVolume;
        if (activity <= 0.0 || maxActivity <= 0.0)
            return TapeHiddenBarMargin(columnWidth);

        double pct = Math.Sqrt(Math.Clamp(activity / maxActivity, 0.0, 1.0));
        double availableWidth = Math.Max(TapeBarMinWidth,
            columnWidth - TapeBarInset * 2.0);
        double width = TapeBarMinWidth
            + (availableWidth - TapeBarMinWidth) * pct;
        width = Math.Clamp(Math.Round(width), TapeBarMinWidth,
            availableWidth);

        double hidden = Math.Max(0.0, availableWidth - width);
        double left = TapeBarInset;
        double right = TapeBarInset;
        if (bucket.LastSide > 0)
            left += hidden;
        else
            right += hidden;

        return new Thickness(Math.Round(left), 2.0, Math.Round(right), 2.0);
    }

    private static Thickness TapeHiddenBarMargin(double columnWidth)
    {
        return new Thickness(Math.Max(0.0, columnWidth), 2.0, 0.0, 2.0);
    }

    private static Thickness RecentProfileMargin(double qty,
        double scaleMaxQty, double columnWidth, bool anchorRight)
    {
        columnWidth = Math.Max(1.0, columnWidth);
        if (qty < 0.5 || scaleMaxQty <= 0.0)
            return RecentHiddenBarMargin(columnWidth, anchorRight);

        double pct = Math.Sqrt(Math.Clamp(qty / scaleMaxQty, 0.0, 1.0));
        double width = Math.Clamp(Math.Round(columnWidth * pct), 3.0,
            columnWidth);
        double hidden = Math.Max(0.0, columnWidth - width);
        return anchorRight
            ? new Thickness(Math.Round(hidden), 0, 0, 0)
            : new Thickness(0, 0, Math.Round(hidden), 0);
    }

    private static Thickness RecentHiddenBarMargin(double columnWidth,
        bool anchorRight)
    {
        columnWidth = Math.Max(0.0, columnWidth);
        return anchorRight
            ? new Thickness(Math.Round(columnWidth), 0, 0, 0)
            : new Thickness(0, 0, Math.Round(columnWidth), 0);
    }

    private static Brush TapeTextBrush(TapeBucket bucket, bool hasTape)
    {
        if (!hasTape)
            return Brushes.White;
        return bucket.LastSide > 0
            ? BrushFor("#D8FFF0")
            : BrushFor("#FFDDE2");
    }

    private static SolidColorBrush BrushFor(string color)
    {
        return DomBrushCache.Get(color);
    }

    private static SolidColorBrush BrushForColorRef(int colorRef,
        string fallback)
    {
        if (colorRef == 0)
            return BrushFor(fallback);

        int r = colorRef & 0xFF;
        int g = (colorRef >> 8) & 0xFF;
        int b = (colorRef >> 16) & 0xFF;
        return DomBrushCache.Get(Color.FromRgb((byte)r, (byte)g, (byte)b));
    }

    private static string ReadAscii(MemoryMappedViewAccessor accessor,
        long offset, int maxBytes)
    {
        byte[] bytes = new byte[maxBytes];
        accessor.ReadArray(offset, bytes, 0, maxBytes);
        int len = Array.IndexOf(bytes, (byte)0);
        if (len < 0)
            len = bytes.Length;
        return System.Text.Encoding.ASCII.GetString(bytes, 0, len);
    }

    private void SelectSize(int index, bool forceCommand)
    {
        if (IsLocked() || index < 0 || index >= _levels.Count)
            return;

        _levels[index].IsSelected = true;
        ForceEntryCursorToFirstSelected();
        if (forceCommand)
            ++_selectionCommandId;
        RefreshUi();
        Publish();
    }

    private void IncludeSizeWithoutMovingCursor(int index)
    {
        if (IsLocked() || index < 0 || index >= _levels.Count)
            return;

        _levels[index].IsSelected = true;
        EnsureEntryCursorIsSelected();

        ++_selectionCommandId;
        RefreshUi();
        Publish();
    }

    private void SelectOnlyIndex(int index)
    {
        for (int i = 0; i < _levels.Count; ++i)
            _levels[i].IsSelected = i == index;

        _selectedIndex = index;
        _activeSequencePosition = 0;
        _remainingForSelected = Math.Max(1, _levels[index].Times);
    }

    private void SelectCompactPresetSize(int size)
    {
        if (IsLocked())
            return;

        int index = _levels.FindIndex(level => level.Size == size);
        if (index < 0)
            return;

        for (int i = 0; i < _levels.Count; ++i)
        {
            _levels[i].IsSelected = i == index;
            _levels[i].Times = 1;
            _levels[i].ProfitTargetTicks = 0.0;
        }

        _selectedIndex = index;
        _activeSequencePosition = 0;
        _remainingForSelected = 1;
        ++_selectionCommandId;
        RefreshUi();
        Publish();
    }

    private void RefreshCompactSizeButtons()
    {
        int selectedSize = _selectedIndex >= 0 && _selectedIndex < _levels.Count
            && _levels[_selectedIndex].IsSelected
            ? _levels[_selectedIndex].Size
            : 0;

        foreach (Button button in _compactSizeButtons)
        {
            int size = ParseIntOr(button.Tag?.ToString() ?? "", -1);
            bool active = size == selectedSize;
            button.Background = BrushFor(active ? "#25A77C" : "#292F3B");
            button.Foreground = active ? BrushFor("#07130D") : Brushes.White;
            button.BorderBrush = BrushFor(active ? "#5AE28E" : "#333B4A");
            button.BorderThickness = new Thickness(active ? 2 : 1);
            button.FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold;
        }
    }

    private void SetTimes(int index, int times)
    {
        if (IsLocked() || index < 0 || index >= _levels.Count)
            return;
        _levels[index].Times = Math.Clamp(times, 1, 20);
        if (index == _selectedIndex)
            _remainingForSelected = Math.Min(_remainingForSelected, _levels[index].Times);
    }

    private void BeginSuccessionHold(int index)
    {
        if (IsLocked())
            return;
        _successionHoldIndex = index;
        _successionHoldCleared = false;
        _successionHoldTimer.Stop();
        _successionHoldTimer.Start();
    }

    private void CompleteSuccessionLeftClick(int index)
    {
        if (IsLocked())
            return;
        bool wasHoldClear =
            _successionHoldCleared && _successionHoldIndex == index;
        CancelSuccessionHold();
        if (wasHoldClear)
            return;
        SetTimes(index, _levels[index].Times + 1);
        IncludeSizeWithoutMovingCursor(index);
    }

    private void CancelSuccessionHold()
    {
        _successionHoldTimer.Stop();
        _successionHoldIndex = -1;
        _successionHoldCleared = false;
    }

    private void SuccessionHoldTimer_Tick(object? sender, EventArgs e)
    {
        _successionHoldTimer.Stop();
        if (_successionHoldIndex < 0
            || _successionHoldIndex >= _levels.Count)
        {
            return;
        }
        SetTimes(_successionHoldIndex, 1);
        IncludeSizeWithoutMovingCursor(_successionHoldIndex);
        _successionHoldCleared = true;
    }

    private void SetTarget(int index, double ticks)
    {
        if (IsLocked() || index < 0 || index >= _levels.Count)
            return;
        _levels[index].ProfitTargetTicks = Math.Max(0, ticks);
    }

    private void BeginTargetHold(int index)
    {
        if (IsLocked())
            return;
        _targetHoldIndex = index;
        _targetHoldCleared = false;
        _targetHoldTimer.Stop();
        _targetHoldTimer.Start();
    }

    private void CompleteTargetLeftClick(int index)
    {
        if (IsLocked())
            return;
        bool wasHoldClear =
            _targetHoldCleared && _targetHoldIndex == index;
        CancelTargetHold();
        if (wasHoldClear)
            return;
        double currentTarget = _levels[index].ProfitTargetTicks;
        SetTarget(index, currentTarget <= 0.0 ? 5.0 : currentTarget + 1.0);
        IncludeSizeWithoutMovingCursor(index);
    }

    private void CancelTargetHold()
    {
        _targetHoldTimer.Stop();
        _targetHoldIndex = -1;
        _targetHoldCleared = false;
    }

    private void TargetHoldTimer_Tick(object? sender, EventArgs e)
    {
        _targetHoldTimer.Stop();
        if (_targetHoldIndex < 0 || _targetHoldIndex >= _levels.Count)
            return;
        SetTarget(_targetHoldIndex, 0);
        IncludeSizeWithoutMovingCursor(_targetHoldIndex);
        _targetHoldCleared = true;
    }

    private void RefreshUi()
    {
        List<int> selectedIndexes = GetSelectedIndexes();
        int totalExposure = 0;

        for (int i = 0; i < _levels.Count; ++i)
        {
            SizeLevel level = _levels[i];
            bool selected = level.IsSelected;
            bool hasTarget = level.ProfitTargetTicks > 0;
            bool repeats = level.Times > 1;

            if (selected)
                totalExposure += level.Size * level.Times;

            _sizeTexts[i].Text = level.Size.ToString();
            _sizeTexts[i].Foreground = selected
                ? BrushFor("#121212")
                : Brushes.White;
            _sizeTexts[i].FontWeight = selected
                ? FontWeights.Bold : FontWeights.SemiBold;
            _sizeCells[i].Background = selected
                ? BrushFor("#C0C0C0")
                : BrushFor("#292F3B");
            _sizeCells[i].BorderBrush = hasTarget
                ? BrushFor("#EF464A")
                : repeats
                    ? BrushFor("#FFAA28")
                    : BrushFor("#333B4A");
            _sizeCells[i].BorderThickness = new Thickness(hasTarget || repeats ? 3 : 1);

            _successionTexts[i].Text = level.Times.ToString();
            _successionTexts[i].Foreground = repeats
                ? BrushFor("#121212")
                : BrushFor("#8E98A8");
            _successionTexts[i].FontWeight = repeats
                ? FontWeights.Bold : FontWeights.SemiBold;
            _successionCells[i].Background = repeats
                ? BrushFor("#FFAA28")
                : Brushes.Transparent;

            _targetTexts[i].Text = hasTarget ? level.ProfitTargetTicks.ToString("0") : "-";
            _targetTexts[i].Foreground = hasTarget
                ? Brushes.White
                : BrushFor("#8E98A8");
            _targetCells[i].Background = hasTarget
                ? BrushFor("#EF464A")
                : Brushes.Transparent;
        }

        SizeLevel selectedLevel = _levels[_selectedIndex];
        if (IsLiteFollowerMode)
        {
            string symbol = string.IsNullOrWhiteSpace(_lastBookSymbol)
                ? _windowDisplayName : _lastBookSymbol;
            Title = $"{_windowDisplayName} - {symbol} [{AppBuild}]";
        }
        else
        {
            Title = GetSelectedIndexes().Count > 0
                ? $"CHRIS DOM - {NextOrderPreviewText()} [{AppBuild}]"
                : $"CHRIS DOM [{AppBuild}]";
        }
        RefreshCompactSizeButtons();
        RefreshOcoManagerUi();

    }

    private string NextOrderPreviewText()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _levels.Count)
            return "next ?";

        SizeLevel selectedLevel = _levels[_selectedIndex];
        int targetTicks = CurrentTargetCommandValue();
        int stopTicks = CurrentStopCommandValue();
        string targetText = targetTicks > 0 ? $" T{targetTicks}" : "";
        string stopText = stopTicks > 0 ? $" S{stopTicks}" : "";
        return $"next {selectedLevel.Size}{targetText}{stopText}";
    }

    private bool IsLocked() => false;

    private List<int> GetSelectedIndexes()
    {
        List<int> indexes = new();
        for (int i = 0; i < _levels.Count; ++i)
        {
            if (_levels[i].IsSelected)
                indexes.Add(i);
        }
        if (indexes.Count == 0)
            return indexes;
        return indexes;
    }

    private int SelectedSequenceIndexOf(int levelIndex)
    {
        List<int> selected = GetSelectedIndexes();
        for (int i = 0; i < selected.Count; ++i)
        {
            if (selected[i] == levelIndex)
                return i;
        }
        return -1;
    }

    private void MoveActiveToSequencePosition(int sequencePosition)
    {
        List<int> selected = GetSelectedIndexes();
        if (selected.Count == 0)
            return;
        _activeSequencePosition = Math.Clamp(sequencePosition, 0, selected.Count - 1);
        _selectedIndex = selected[_activeSequencePosition];
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
        ++_selectionCommandId;
    }

    private void ResetEntryCursorToFirstSelected()
    {
        if (_levels.Count == 0)
            return;

        List<int> selected = GetSelectedIndexes();
        if (selected.Count == 0)
        {
            _selectedIndex = Math.Clamp(_selectedIndex, 0, _levels.Count - 1);
            _levels[_selectedIndex].IsSelected = true;
            selected = GetSelectedIndexes();
        }

        _activeSequencePosition = 0;
        _selectedIndex = selected[0];
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
        ++_selectionCommandId;
        ++_resetCommandId;
    }

    private void ForceEntryCursorToFirstSelected()
    {
        if (_levels.Count == 0)
            return;

        List<int> selected = GetSelectedIndexes();
        if (selected.Count == 0)
        {
            _selectedIndex = Math.Clamp(_selectedIndex, 0, _levels.Count - 1);
            _levels[_selectedIndex].IsSelected = true;
            selected = GetSelectedIndexes();
        }

        _activeSequencePosition = 0;
        _selectedIndex = selected[0];
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
    }

    private void EnsureEntryCursorIsSelected()
    {
        if (_levels.Count == 0)
            return;

        List<int> selected = GetSelectedIndexes();
        if (selected.Count == 0)
        {
            _selectedIndex = Math.Clamp(_selectedIndex, 0, _levels.Count - 1);
            _levels[_selectedIndex].IsSelected = true;
            selected = GetSelectedIndexes();
        }

        int sequenceIndex = SelectedSequenceIndexOf(_selectedIndex);
        if (sequenceIndex >= 0)
        {
            _activeSequencePosition = sequenceIndex;
            _remainingForSelected = Math.Clamp(
                _remainingForSelected,
                1,
                Math.Max(1, _levels[_selectedIndex].Times));
            return;
        }

        _activeSequencePosition = 0;
        _selectedIndex = selected[0];
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
    }

    private void Advance()
    {
        if (IsLocked())
            return;
        if (GetSelectedIndexes().Count == 0)
            SelectSize(_selectedIndex, true);
        if (_remainingForSelected > 1)
            --_remainingForSelected;
        else
        {
            List<int> selected = GetSelectedIndexes();
            if (selected.Count > 0)
                MoveActiveToSequencePosition(
                    Math.Min(selected.Count - 1, _activeSequencePosition + 1));
        }
        RefreshUi();
        Publish();
    }

    private void Back()
    {
        if (IsLocked())
            return;
        if (GetSelectedIndexes().Count == 0)
            SelectSize(_selectedIndex, true);
        MoveActiveToSequencePosition(Math.Max(0, _activeSequencePosition - 1));
        RefreshUi();
        Publish();
    }

    private void ResetSequence()
    {
        if (IsLocked())
            return;
        ResetEntryCursorToFirstSelected();
        RefreshUi();
        Publish();
    }

    private void ResetAfterFlatPosition()
    {
        if (IsLocked())
            return;

        SendFlatCancelOrdersIfEnabled();
        ResetEntryCursorToFirstSelected();
        _lastOrderBridgeStatus = "FLAT size reset";
        RefreshUi();
        Publish();
    }

    private void SendFlatCancelOrdersIfEnabled()
    {
        if (IsLiteFollowerMode)
            return;

        if (FlatCancelOrdersToggle?.IsChecked != true)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (nowMs - _lastFlatCancelCommandMs < 750)
            return;

        ulong commandId = WriteBridgeCommand(CmdCancelAll, 0, 0.0, 0,
            0, 0.0, 0, requireArm: false);
        if (commandId != 0)
        {
            _lastFlatCancelCommandMs = nowMs;
            _lastOrderBridgeStatus = "FLAT cancel sent";
        }
    }

    private void MoveActiveRow(int direction)
    {
        if (IsLocked() || direction == 0 || _levels.Count == 0)
            return;

        int from = Math.Clamp(_selectedIndex, 0, _levels.Count - 1);
        int to = from + (direction < 0 ? -1 : 1);
        if (to < 0 || to >= _levels.Count)
            return;

        SizeLevel moving = _levels[from];
        _levels[from] = _levels[to];
        _levels[to] = moving;

        _selectedIndex = to;
        int sequenceIndex = SelectedSequenceIndexOf(_selectedIndex);
        _activeSequencePosition = sequenceIndex >= 0 ? sequenceIndex : 0;
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
        ++_selectionCommandId;
        RefreshUi();
        Publish();
    }

    private void LoadDefaultPlan()
    {
        foreach (SizeLevel level in _levels)
        {
            level.IsSelected = false;
            level.Times = 1;
            level.ProfitTargetTicks = 0;
        }

        if (LoadSavedDefaultPlan())
        {
            ++_selectionCommandId;
            return;
        }

        int[] defaultIndexes = { 0 }; // Keep flat/reset simple unless saved otherwise.
        foreach (int index in defaultIndexes)
        {
            if (index >= 0 && index < _levels.Count)
                _levels[index].IsSelected = true;
        }

        _selectedIndex = 0;
        _activeSequencePosition = 0;
        _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
        ++_selectionCommandId;
    }

    private bool LoadSavedDefaultPlan()
    {
        try
        {
            if (!File.Exists(DefaultPlanPath))
                return false;

            string[] lines = File.ReadAllLines(DefaultPlanPath);
            if (lines.Length < SlotCount)
                return false;

            for (int i = 0; i < SlotCount; ++i)
            {
                string[] parts = lines[i].Split(',');
                if (parts.Length < 4)
                    return false;

                _levels[i].Size = ParseIntOr(parts[0], _levels[i].Size);
                _levels[i].IsSelected = ParseIntOr(parts[1], 0) != 0;
                _levels[i].Times = Math.Clamp(ParseIntOr(parts[2], 1), 1, 20);
                _levels[i].ProfitTargetTicks =
                    Math.Max(0.0, ParseDoubleOr(parts[3], 0.0));
            }

            List<int> selected = GetSelectedIndexes();
            _selectedIndex = selected.Count > 0 ? selected[0] : 0;
            _activeSequencePosition = 0;
            _remainingForSelected = Math.Max(1, _levels[_selectedIndex].Times);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void SaveCurrentPlanAsDefault()
    {
        Directory.CreateDirectory(SettingsDirectory);
        List<string> lines = new();
        for (int i = 0; i < SlotCount; ++i)
        {
            SizeLevel level = _levels[i];
            lines.Add(string.Join(",",
                level.Size,
                level.IsSelected ? 1 : 0,
                level.Times,
                level.ProfitTargetTicks.ToString("0.##")));
        }
        File.WriteAllLines(DefaultPlanPath, lines);
    }

    private static int ParseIntOr(string text, int fallback)
    {
        return int.TryParse(text, out int value) ? value : fallback;
    }

    private static double ParseDoubleOr(string text, double fallback)
    {
        return double.TryParse(text, out double value) ? value : fallback;
    }

    private void Publish(bool enabled = true)
    {
        if (_accessor == null)
            return;

        SizeLevel selectedLevel = _levels[_selectedIndex];
        const int publishedQty = 0;
        int nextQuantity = GetSelectedIndexes().Count > 0
            ? selectedLevel.Size : publishedQty;
        uint seq = ++_sequence;
        if ((seq & 1u) == 0)
            ++seq;
        _sequence = seq;

        _accessor.Write(4, seq);
        _accessor.Write(0, LayoutVersion);
        _accessor.Write(8, enabled ? 1 : 0);
        _accessor.Write(12, IsLocked() ? 1 : 0);
        _accessor.Write(16, ++_updateCounter);
        _accessor.Write(24, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _accessor.Write(32, _resetCommandId);
        _accessor.Write(36, _selectionCommandId);
        _accessor.Write(40, _selectedIndex);
        _accessor.Write(44, nextQuantity);
        _accessor.Write(48, selectedLevel.Times);
        _accessor.Write(52, _remainingForSelected);
        _accessor.Write(56, selectedLevel.ProfitTargetTicks > 0 ? 1 : 0);
        _accessor.Write(64, selectedLevel.ProfitTargetTicks);
        _accessor.Write(72, SlotCount);
        _accessor.Write(76, _entryCommandId);
        _accessor.Write(80, _entryCommandSide);

        for (int i = 0; i < SlotCount; ++i)
        {
            SizeLevel level = _levels[i];
            long offset = HeaderSize + i * SlotSize;
            _accessor.Write(offset + 0, level.IsSelected ? level.Size : 0);
            _accessor.Write(offset + 4, level.Times);
            _accessor.Write(offset + 8, level.ProfitTargetTicks > 0 ? 1 : 0);
            _accessor.Write(offset + 16, level.ProfitTargetTicks);
        }

        _accessor.Write(4, seq + 1);
    }

    private void PublishBridgeHeartbeat(bool enabled = true)
    {
        if (_bridgeAccessor == null)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _bridgeAccessor.Write(0, BridgeLayoutVersion);
        _bridgeAccessor.Write(12, enabled ? 1 : 0);
        _bridgeAccessor.Write(24, ++_appBridgeHeartbeat);
        _bridgeAccessor.Write(40, nowMs);

        int layout = _bridgeAccessor.ReadInt32(0);
        if (layout != BridgeLayoutVersion)
            return;

        _sierraGlobalSimulation = _bridgeAccessor.ReadInt32(20) != 0;
        _lastSierraBridgeHeartbeat = _bridgeAccessor.ReadInt64(32);
        _lastSierraBridgeUnixMs = _bridgeAccessor.ReadInt64(48);
        ApplySimulationSkin();
    }

    private void PublishCommandProbe()
    {
        if (_commandAccessor == null)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (nowMs - _lastProbeSentMs < 1000)
            return;

        ulong head = _commandAccessor.ReadUInt64(0);
        ulong tail = _commandAccessor.ReadUInt64(64);
        if (head - tail >= RingSlotCount)
        {
            _lastProbeStatus = "CMD full";
            return;
        }

        ulong commandId = WriteBridgeCommand(CmdNop, 0, 0.0, 0);
        if (commandId != 0)
        {
            _lastProbeCommandId = commandId;
            _lastProbeSentMs = nowMs;
            _lastProbeStatus = "CMD sent";
        }
    }

    private ulong WriteBridgeCommand(uint action, int qty, double price,
        int targetTicks)
        => WriteBridgeCommand(action, qty, price, targetTicks, 0, 0.0, 0);

    private ulong WriteBridgeCommand(uint action, int qty, double price,
        int targetTicks, long targetOrderId, double newPrice)
        => WriteBridgeCommand(action, qty, price, targetTicks, targetOrderId,
            newPrice, 0);

    private ulong WriteBridgeCommand(uint action, int qty, double price,
        int targetTicks, long targetOrderId, double newPrice, int stopPoints,
        bool requireArm = true)
    {
        if (IsLiteFollowerMode)
        {
            _lastOrderBridgeStatus = "CMD blocked read-only";
            return 0;
        }

        if (_commandAccessor == null)
            return 0;
        if (requireArm && action != CmdNop && OrderArmToggle.IsChecked != true)
        {
            _lastOrderBridgeStatus = "CMD blocked ARM off";
            return 0;
        }

        ulong head = _commandAccessor.ReadUInt64(0);
        ulong tail = _commandAccessor.ReadUInt64(64);
        if (head - tail >= RingSlotCount)
        {
            _lastOrderBridgeStatus = "CMD full";
            return 0;
        }

        ulong commandId = _nextProbeCommandId++;
        long slotOffset = RingHeaderSize
            + (long)(head & RingSlotMask) * RingSlotSize;
        uint commandFlags = 0;
        string ocoMode = NormalizeOcoMode(_ocoMode);
        _ocoMode = ocoMode;
        if ((action == CmdBuyLimit || action == CmdSellLimit)
            && ocoMode == "STOP"
            && targetTicks <= 0)
        {
            commandFlags |= CommandFlagStopOnly;
            targetTicks = 0;
        }

        byte[] clear = new byte[RingSlotSize];
        _commandAccessor.WriteArray(slotOffset, clear, 0, clear.Length);
        _commandAccessor.Write(slotOffset + 0, commandId);
        _commandAccessor.Write(slotOffset + 8, action);
        _commandAccessor.Write(slotOffset + 12, commandFlags);
        _commandAccessor.Write(slotOffset + 16, targetOrderId);
        _commandAccessor.Write(slotOffset + 24, price);
        _commandAccessor.Write(slotOffset + 32, newPrice);
        _commandAccessor.Write(slotOffset + 40, qty);
        _commandAccessor.Write(slotOffset + 44, targetTicks);
        _commandAccessor.Write(slotOffset + 48, Stopwatch.GetTimestamp());
        _commandAccessor.Write(slotOffset + 56, stopPoints);
        _commandAccessor.Write(slotOffset + 60, 0u);
        _commandAccessor.Write(0, head + 1);
        AppendBridgeLog($"SEND cmd={commandId} action={action} qty={qty} " +
            $"flags={commandFlags} price={price:0.00} "
            + $"targetTicks={targetTicks} stop={stopPoints} "
            + $"targetOrder={targetOrderId} newPrice={newPrice:0.00} "
            + $"head={head + 1}");
        return commandId;
    }

    private static void AppendBridgeLog(string line)
    {
        if (!EnableBridgeDiskLogging)
            return;

        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.AppendAllText(BridgeLogPath,
                $"{DateTimeOffset.Now:O} {line}{Environment.NewLine}");
        }
        catch
        {
            // Temporary diagnostics only; never let logging affect the DOM.
        }
    }

    private void DrainStatusProbe()
    {
        if (_statusAccessor == null)
            return;

        ulong tail = _statusAccessor.ReadUInt64(64);
        ulong head = _statusAccessor.ReadUInt64(0);
        while (tail != head)
        {
            long slotOffset = RingHeaderSize
                + (long)(tail & RingSlotMask) * RingSlotSize;
            ulong commandId = _statusAccessor.ReadUInt64(slotOffset + 0);
            uint statusCode = _statusAccessor.ReadUInt32(slotOffset + 8);
            int errorCode = _statusAccessor.ReadInt32(slotOffset + 12);
            long sierraOrderId = _statusAccessor.ReadInt64(slotOffset + 16);
            double statusPrice = _statusAccessor.ReadDouble(slotOffset + 24);
            long clientQpcEcho = _statusAccessor.ReadInt64(slotOffset + 56);
            string message = ReadAscii(_statusAccessor, slotOffset + 64, 56);
            AppendBridgeLog($"STATUS cmd={commandId} code={statusCode} " +
                $"err={errorCode} orderId={sierraOrderId} " +
                $"price={statusPrice:0.00} msg={message}");

            if (commandId != 0)
            {
                if (clientQpcEcho > 0)
                {
                    _lastProbeRoundTripMs =
                        (Stopwatch.GetTimestamp() - clientQpcEcho)
                        * 1000.0 / Stopwatch.Frequency;
                }
                bool ping = string.Equals(message, "PING_OK",
                    StringComparison.OrdinalIgnoreCase);
                if (ping)
                {
                    _lastProbeStatus = statusCode == 0
                        ? $"CMD ok {commandId}"
                        : $"CMD reject {errorCode} {message}";
                }
                else
                {
                    TrackOrderStatus(commandId, statusCode, sierraOrderId,
                        statusPrice, message);
                    if (statusCode == 0
                        && (message.StartsWith("SIM_MOVE_",
                            StringComparison.OrdinalIgnoreCase)
                            || message.StartsWith("BRIDGE_MOVE_",
                            StringComparison.OrdinalIgnoreCase)))
                    {
                        _lastOrderBridgeStatus =
                            $"{message} n={sierraOrderId} @{statusPrice:0.00}";
                    }
                    else if (statusCode == 0
                        && (message.StartsWith("SIM_FLATTEN_",
                            StringComparison.OrdinalIgnoreCase)
                            || message.StartsWith("BRIDGE_FLATTEN_",
                            StringComparison.OrdinalIgnoreCase)))
                    {
                        _lastOrderBridgeStatus = message;
                    }
                    else
                    {
                        _lastOrderBridgeStatus = statusCode == 0
                            ? $"BRIDGE OK id {sierraOrderId} @{statusPrice:0.00}"
                            : $"BRIDGE REJECT {errorCode} {message}";
                    }
                }
                _lastProbeCommandId = commandId;
            }

            ++tail;
        }
        _statusAccessor.Write(64, tail);
    }

    private void ReadWorkingOrdersSnapshot()
    {
        OpenWorkingOrdersMemoryIfNeeded();
        if (_workingOrdersAccessor == null)
            return;

        uint seq1 = _workingOrdersAccessor.ReadUInt32(4);
        if ((seq1 & 1u) != 0)
            return;

        int layout = _workingOrdersAccessor.ReadInt32(0);
        int enabled = _workingOrdersAccessor.ReadInt32(8);
        int count = _workingOrdersAccessor.ReadInt32(12);
        long updateMs = _workingOrdersAccessor.ReadInt64(24);
        if (layout != WorkingOrdersLayoutVersion || enabled == 0)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        PruneOptimisticOrderMoves(nowMs);
        count = Math.Clamp(count, 0, WorkingOrderSlotCount);
        Dictionary<long, WorkingOrderMarker> next = new();
        for (int i = 0; i < count; ++i)
        {
            long offset = WorkingOrdersHeaderSize
                + i * WorkingOrderSlotSize;
            long orderId = _workingOrdersAccessor.ReadInt64(offset + 0);
            int side = _workingOrdersAccessor.ReadInt32(offset + 8);
            int qty = _workingOrdersAccessor.ReadInt32(offset + 12);
            double price = _workingOrdersAccessor.ReadDouble(offset + 16);
            int flags = _workingOrdersAccessor.ReadInt32(offset + 28);
            if (qty <= 0 && (flags & WorkingOrderFlagAttached) != 0)
                qty = 1;
            if (orderId <= 0 || side == 0 || qty <= 0 || price <= 0.0)
                continue;
            price = OrderPriceWithOptimisticMove(orderId, price, nowMs);

            next[orderId] = new WorkingOrderMarker
            {
                OrderId = orderId,
                IsBuy = side > 0,
                Qty = qty,
                Price = price,
                IsAttached = (flags & WorkingOrderFlagAttached) != 0,
                IsLimit = (flags & WorkingOrderFlagLimit) != 0,
                IsDomBracket = (flags & WorkingOrderFlagDomBracket) != 0
            };
        }

        uint seq2 = _workingOrdersAccessor.ReadUInt32(4);
        if (seq1 != seq2 || (seq2 & 1u) != 0)
            return;

        if (next.Count > 0)
        {
            _workingOrdersFeedTrusted = true;
            _lastNonEmptyWorkingOrdersSeenMs = nowMs;
            _emptyWorkingOrdersFirstSeenMs = 0;
        }
        else if (_workingOrders.Count > 0)
        {
            if (_emptyWorkingOrdersFirstSeenMs == 0)
                _emptyWorkingOrdersFirstSeenMs = nowMs;
            if (nowMs - _emptyWorkingOrdersFirstSeenMs
                < WorkingOrdersEmptySnapshotGraceMs)
            {
                _confirmedWorkingOrderCount = _workingOrders.Count;
                _lastWorkingOrdersUnixMs = updateMs;
                return;
            }
        }
        else
        {
            _emptyWorkingOrdersFirstSeenMs = 0;
        }

        if (_workingOrdersFeedTrusted || _workingOrders.Count == 0)
        {
            ReplaceWorkingOrdersFromSnapshot(next);
        }
        _confirmedWorkingOrderCount = _workingOrders.Count;
        _lastWorkingOrdersUnixMs = updateMs;
    }

    private void ReplaceWorkingOrdersFromSnapshot(
        Dictionary<long, WorkingOrderMarker> snapshot)
    {
        if (_workingOrders.Count == 0)
        {
            foreach (KeyValuePair<long, WorkingOrderMarker> kv in snapshot)
                _workingOrders[kv.Key] = kv.Value;
            return;
        }

        List<WorkingOrderMarker>? pending = null;
        foreach (WorkingOrderMarker marker in _workingOrders.Values)
        {
            if (marker.OrderId >= 0)
                continue;
            pending ??= new List<WorkingOrderMarker>();
            pending.Add(marker);
        }

        _workingOrders.Clear();
        foreach (KeyValuePair<long, WorkingOrderMarker> kv in snapshot)
            _workingOrders[kv.Key] = kv.Value;

        if (pending == null)
            return;
        foreach (WorkingOrderMarker marker in pending)
            _workingOrders[marker.OrderId] = marker;
    }

    private void TrackOrderStatus(ulong commandId, uint statusCode,
        long orderId, double price, string message)
    {
        long pendingOrderId = commandId > 0 && commandId <= long.MaxValue
            ? -(long)commandId : 0;
        WorkingOrderMarker? pendingMarker = null;
        if (pendingOrderId != 0
            && _workingOrders.TryGetValue(pendingOrderId,
                out WorkingOrderMarker? foundPending))
        {
            pendingMarker = foundPending;
            _workingOrders.Remove(pendingOrderId);
        }

        if (statusCode != 0)
            return;

        if (message.StartsWith("BRIDGE_BUY_LIMIT_ACCEPTED",
                StringComparison.OrdinalIgnoreCase)
            && orderId > 0 && price > 0.0)
        {
            _workingOrders[orderId] = new WorkingOrderMarker
            {
                OrderId = orderId,
                IsBuy = true,
                Qty = pendingMarker?.Qty ?? 1,
                Price = price,
                IsAttached = false,
                IsLimit = true,
                IsDomBracket = false
            };
            return;
        }

        if (message.StartsWith("BRIDGE_SELL_LIMIT_ACCEPTED",
                StringComparison.OrdinalIgnoreCase)
            && orderId > 0 && price > 0.0)
        {
            _workingOrders[orderId] = new WorkingOrderMarker
            {
                OrderId = orderId,
                IsBuy = false,
                Qty = pendingMarker?.Qty ?? 1,
                Price = price,
                IsAttached = false,
                IsLimit = true,
                IsDomBracket = false
            };
            return;
        }

        if (message.StartsWith("BRIDGE_MOVE_ORDER_SENT",
                StringComparison.OrdinalIgnoreCase)
            && orderId > 0 && price > 0.0)
        {
            ApplyLocalOrderMove(orderId, price);
            return;
        }

        if (message.StartsWith("BRIDGE_CANCEL_ORDER_SENT",
                StringComparison.OrdinalIgnoreCase)
            && orderId > 0)
        {
            _workingOrders.Remove(orderId);
            _optimisticOrderMoves.Remove(orderId);
            return;
        }

        if (message.StartsWith("SIM_FLATTEN_",
                StringComparison.OrdinalIgnoreCase)
            || message.StartsWith("BRIDGE_FLATTEN_",
                StringComparison.OrdinalIgnoreCase))
        {
            _workingOrders.Clear();
            _optimisticOrderMoves.Clear();
        }
    }

    private void ShowTradeJournalWindow()
    {
        if (_tradeJournalWindow == null || !_tradeJournalWindow.IsLoaded)
        {
            _tradeJournalWindow = new TradeJournalWindow
            {
                Owner = this,
                Topmost = Topmost
            };
            _tradeJournalWindow.Closed += (_, _) =>
                _tradeJournalWindow = null;
        }

        _tradeJournalWindow.Show();
        RefreshTradeJournalWindow();
        _tradeJournalWindow.Activate();
    }

    private void ToggleTradeJournalWindow()
    {
        if (_tradeJournalWindow != null && _tradeJournalWindow.IsVisible)
        {
            _tradeJournalWindow.Hide();
            return;
        }

        ShowTradeJournalWindow();
    }

    private void RefreshTradeJournalWindow()
    {
        if (_tradeJournalWindow == null)
            return;
        _tradeJournalWindow.UpdateSnapshot(BuildTradeDashboardSnapshot());
    }

    private void ShowTradeInsightsWindow()
    {
        if (_tradeInsightsWindow == null || !_tradeInsightsWindow.IsLoaded)
        {
            _tradeInsightsWindow = new TradeInsightsWindow
            {
                Owner = this,
                Topmost = Topmost
            };
            _tradeInsightsWindow.Closed += (_, _) =>
                _tradeInsightsWindow = null;
        }

        _tradeInsightsWindow.Show();
        RefreshTradeInsightsWindow();
        _tradeInsightsWindow.Activate();
    }

    private void ToggleTradeInsightsWindow()
    {
        if (_tradeInsightsWindow != null && _tradeInsightsWindow.IsVisible)
        {
            _tradeInsightsWindow.Hide();
            return;
        }

        ShowTradeInsightsWindow();
    }

    private void RefreshTradeInsightsWindow()
    {
        if (_tradeInsightsWindow == null)
            return;

        _tradeInsightsWindow.UpdateTrades(BuildTradeInsightEntries());
    }

    private IReadOnlyList<TradeJournalEntry> BuildTradeInsightEntries()
    {
        List<TradeJournalEntry> entries = _completedTradeJournalEntries
            .ToList();
        if (_openTradeJournalEntry != null)
            entries.Add(_openTradeJournalEntry);
        return entries;
    }

    private double ResolveTradeJournalMarkPrice(double lastPrice,
        double bid, double ask, double fallback)
    {
        if (lastPrice > 0.0 && double.IsFinite(lastPrice))
            return lastPrice;
        if (bid > 0.0 && ask > 0.0 && double.IsFinite(bid)
            && double.IsFinite(ask))
            return (bid + ask) * 0.5;
        if (bid > 0.0 && double.IsFinite(bid))
            return bid;
        if (ask > 0.0 && double.IsFinite(ask))
            return ask;
        return fallback > 0.0 && double.IsFinite(fallback)
            ? fallback : _lastJournalMarkPrice;
    }

    private void UpdateTradeJournal(string symbol, int positionQty,
        double positionAvgPrice, double markPrice)
    {
        if (string.IsNullOrWhiteSpace(symbol))
            symbol = _lastBookSymbol;
        if (markPrice > 0.0 && double.IsFinite(markPrice))
            _lastJournalMarkPrice = markPrice;

        if (positionQty == 0)
        {
            if (_openTradeJournalEntry != null)
                CloseTradeJournalEntry(_openTradeJournalEntry,
                    _lastFillPrice > 0.0 ? _lastFillPrice : markPrice,
                    "CLOSED");
            WriteTradeJournalSnapshotThrottled();
            RefreshTradeJournalWindow();
            RefreshTradeInsightsWindow();
            return;
        }

        int sideSign = positionQty > 0 ? 1 : -1;
        string side = sideSign > 0 ? "LONG" : "SHORT";
        int qty = Math.Abs(positionQty);
        double entryPrice = positionAvgPrice > 0.0
            ? positionAvgPrice : markPrice;

        if (_openTradeJournalEntry == null
            || !string.Equals(_openTradeJournalEntry.Side, side,
                StringComparison.OrdinalIgnoreCase))
        {
            if (_openTradeJournalEntry != null)
                CloseTradeJournalEntry(_openTradeJournalEntry, markPrice,
                    "FLIPPED");

            _openTradeJournalEntry = new TradeJournalEntry
            {
                Id = _nextTradeJournalId++,
                Symbol = symbol,
                Side = side,
                Quantity = qty,
                OpenTime = DateTime.Now,
                EntryPrice = entryPrice,
                CurrentPrice = markPrice,
                Status = "OPEN",
                MaePoints = 0.0,
                MfePoints = 0.0
            };
        }
        else
        {
            _openTradeJournalEntry.Symbol = symbol;
            _openTradeJournalEntry.Quantity = qty;
            if (entryPrice > 0.0)
                _openTradeJournalEntry.EntryPrice = entryPrice;
            _openTradeJournalEntry.CurrentPrice = markPrice;
        }

        UpdateOpenTradeExcursion(_openTradeJournalEntry, markPrice);
        WriteTradeJournalSnapshotThrottled();
        RefreshTradeJournalWindow();
        RefreshTradeInsightsWindow();
    }

    private void UpdateOpenTradeExcursion(TradeJournalEntry entry,
        double markPrice)
    {
        if (entry.EntryPrice <= 0.0 || markPrice <= 0.0)
            return;

        int sideSign = string.Equals(entry.Side, "LONG",
            StringComparison.OrdinalIgnoreCase) ? 1 : -1;
        double points = (markPrice - entry.EntryPrice) * sideSign;
        double pointValue = ContractPointValueForSymbol(entry.Symbol);
        entry.CurrentPrice = markPrice;
        entry.PnlPoints = points;
        entry.PnlDollars = points * entry.Quantity * pointValue;
        entry.MfePoints = Math.Max(entry.MfePoints, points);
        entry.MaePoints = Math.Min(entry.MaePoints, points);
        entry.MfeDollars = entry.MfePoints * entry.Quantity * pointValue;
        entry.MaeDollars = entry.MaePoints * entry.Quantity * pointValue;
    }

    private void CloseTradeJournalEntry(TradeJournalEntry entry,
        double exitPrice, string status)
    {
        if (exitPrice <= 0.0 || !double.IsFinite(exitPrice))
            exitPrice = entry.CurrentPrice > 0.0
                ? entry.CurrentPrice : entry.EntryPrice;

        entry.ExitPrice = exitPrice;
        entry.CurrentPrice = exitPrice;
        entry.CloseTime = DateTime.Now;
        entry.Status = status;
        UpdateOpenTradeExcursion(entry, exitPrice);
        _completedTradeJournalEntries.Add(entry);
        AppendCompletedTradeJournalEntry(entry);
        _openTradeJournalEntry = null;
    }

    private TradeDashboardSnapshot BuildTradeDashboardSnapshot()
    {
        TradeDashboardSnapshot snapshot = new()
        {
            Symbol = string.IsNullOrWhiteSpace(_lastBookSymbol)
                ? "NO SYMBOL" : _lastBookSymbol,
            Position = _positionQty == 0 ? "FLAT"
                : $"{(_positionQty > 0 ? "LONG" : "SHORT")} {Math.Abs(_positionQty)}",
            Average = _positionAvgPrice > 0.0
                ? $"Avg {_positionAvgPrice:0.00}" : "Avg -",
            Mark = _lastJournalMarkPrice > 0.0
                ? $"Mark {_lastJournalMarkPrice:0.00}" : "Mark -",
            OpenPnl = FormatDollars(_openTradeJournalEntry?.PnlDollars ?? 0.0),
            TotalPnl = FormatDollars(_completedTradeJournalEntries
                .Sum(t => t.PnlDollars)),
            TradeCount = _completedTradeJournalEntries.Count.ToString(
                CultureInfo.InvariantCulture),
            WinRate = FormatWinRate(),
            BestMfe = FormatPoints(_completedTradeJournalEntries
                .Concat(_openTradeJournalEntry != null
                    ? new[] { _openTradeJournalEntry }
                    : Array.Empty<TradeJournalEntry>())
                .Select(t => t.MfePoints)
                .DefaultIfEmpty(0.0).Max()),
            WorstMae = FormatPoints(_completedTradeJournalEntries
                .Concat(_openTradeJournalEntry != null
                    ? new[] { _openTradeJournalEntry }
                    : Array.Empty<TradeJournalEntry>())
                .Select(t => t.MaePoints)
                .DefaultIfEmpty(0.0).Min())
        };

        if (_openTradeJournalEntry != null)
            snapshot.Trades.Add(ToTradeRow(_openTradeJournalEntry));

        foreach (TradeJournalEntry entry in _completedTradeJournalEntries
            .OrderByDescending(t => t.CloseTime ?? t.OpenTime)
            .Take(200))
        {
            snapshot.Trades.Add(ToTradeRow(entry));
        }

        foreach (WorkingOrderMarker order in _workingOrders.Values
            .Where(o => o.OrderId != 0)
            .OrderBy(o => o.Price))
        {
            snapshot.Orders.Add(new OpenOrderRow
            {
                Side = order.IsBuy ? "BUY" : "SELL",
                Qty = order.Qty.ToString(CultureInfo.InvariantCulture),
                Price = order.Price.ToString("0.00", CultureInfo.InvariantCulture),
                Type = order.IsAttached
                    ? (order.IsDomBracket ? "Bracket" : "Attached")
                    : (order.IsLimit ? "Limit" : "Order"),
                Id = Math.Abs(order.OrderId).ToString(CultureInfo.InvariantCulture)
            });
        }

        return snapshot;
    }

    private TradeJournalRow ToTradeRow(TradeJournalEntry entry)
    {
        bool open = entry.CloseTime == null;
        string status = open ? "OPEN"
            : entry.PnlDollars > 0.0 ? "WIN"
            : entry.PnlDollars < 0.0 ? "LOSS"
            : "BE";
        return new TradeJournalRow
        {
            Status = status,
            Time = open
                ? entry.OpenTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                : entry.CloseTime.GetValueOrDefault().ToString("HH:mm:ss",
                    CultureInfo.InvariantCulture),
            Symbol = entry.Symbol,
            Side = entry.Side,
            Qty = entry.Quantity.ToString(CultureInfo.InvariantCulture),
            Entry = entry.EntryPrice.ToString("0.00", CultureInfo.InvariantCulture),
            Exit = open
                ? entry.CurrentPrice.ToString("0.00", CultureInfo.InvariantCulture)
                : entry.ExitPrice.ToString("0.00", CultureInfo.InvariantCulture),
            Pnl = FormatDollars(entry.PnlDollars),
            Points = FormatPoints(entry.PnlPoints),
            Mae = FormatPoints(entry.MaePoints),
            Mfe = FormatPoints(entry.MfePoints),
            Notes = entry.Notes
        };
    }

    private string FormatWinRate()
    {
        int count = _completedTradeJournalEntries.Count;
        if (count == 0)
            return "Win -";
        int wins = _completedTradeJournalEntries.Count(t => t.PnlDollars > 0.0);
        double rate = wins * 100.0 / count;
        return $"Win {rate:0}%";
    }

    private static string FormatDollars(double value)
    {
        string sign = value > 0.0 ? "+" : "";
        return sign + value.ToString("$0.00;-$0.00;$0.00",
            CultureInfo.InvariantCulture);
    }

    private static string FormatPoints(double value)
    {
        string sign = value > 0.0 ? "+" : "";
        return sign + value.ToString("0.00;-0.00;0.00",
            CultureInfo.InvariantCulture);
    }

    private static double ContractPointValueForSymbol(string symbol)
    {
        string upper = symbol.ToUpperInvariant();
        if (upper.Contains("MNQ", StringComparison.Ordinal))
            return 2.0;
        if (upper.Contains("NQ", StringComparison.Ordinal))
            return 20.0;
        if (upper.Contains("MES", StringComparison.Ordinal))
            return 5.0;
        if (upper.Contains("ES", StringComparison.Ordinal))
            return 50.0;
        if (upper.Contains("MYM", StringComparison.Ordinal))
            return 0.5;
        if (upper.Contains("YM", StringComparison.Ordinal))
            return 5.0;
        return 1.0;
    }

    private void LoadTradeJournal()
    {
        if (!File.Exists(TradeJournalPath))
            return;

        try
        {
            foreach (string line in File.ReadLines(TradeJournalPath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] p = line.Split(',');
                if (p.Length < 15)
                    continue;
                if (!long.TryParse(p[0], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out long id))
                    continue;

                TradeJournalEntry entry = new()
                {
                    Id = id,
                    OpenTime = DateTime.Parse(p[1], CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind),
                    CloseTime = string.IsNullOrWhiteSpace(p[2]) ? null
                        : DateTime.Parse(p[2], CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind),
                    Symbol = p[3],
                    Side = p[4],
                    Quantity = ParseInt(p[5]),
                    EntryPrice = ParseDouble(p[6]),
                    ExitPrice = ParseDouble(p[7]),
                    CurrentPrice = ParseDouble(p[7]),
                    PnlPoints = ParseDouble(p[8]),
                    PnlDollars = ParseDouble(p[9]),
                    MaePoints = ParseDouble(p[10]),
                    MfePoints = ParseDouble(p[11]),
                    MaeDollars = ParseDouble(p[12]),
                    MfeDollars = ParseDouble(p[13]),
                    Status = p[14]
                };
                _completedTradeJournalEntries.Add(entry);
                _nextTradeJournalId = Math.Max(_nextTradeJournalId, id + 1);
            }
        }
        catch
        {
            // The journal should never stop the DOM from loading.
        }
    }

    private static int ParseInt(string text)
    {
        return int.TryParse(text, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int value) ? value : 0;
    }

    private static double ParseDouble(string text)
    {
        return double.TryParse(text, NumberStyles.Float,
            CultureInfo.InvariantCulture, out double value) ? value : 0.0;
    }

    private void AppendCompletedTradeJournalEntry(TradeJournalEntry entry)
    {
        try
        {
            bool needsHeader = !File.Exists(TradeJournalPath);
            using StreamWriter writer = new(TradeJournalPath, append: true);
            if (needsHeader)
            {
                writer.WriteLine("id,openTime,closeTime,symbol,side,qty,entry,exit,pnlPoints,pnlDollars,maePoints,mfePoints,maeDollars,mfeDollars,status");
            }
            writer.WriteLine(string.Join(",",
                entry.Id.ToString(CultureInfo.InvariantCulture),
                entry.OpenTime.ToString("O", CultureInfo.InvariantCulture),
                entry.CloseTime?.ToString("O", CultureInfo.InvariantCulture) ?? "",
                entry.Symbol,
                entry.Side,
                entry.Quantity.ToString(CultureInfo.InvariantCulture),
                entry.EntryPrice.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.ExitPrice.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.PnlPoints.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.PnlDollars.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.MaePoints.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.MfePoints.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.MaeDollars.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.MfeDollars.ToString("0.########",
                    CultureInfo.InvariantCulture),
                entry.Status));
        }
        catch
        {
            // Best effort logging; trading controls should remain responsive.
        }
    }

    private void WriteTradeJournalSnapshotThrottled()
    {
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (nowMs - _lastTradeJournalSnapshotWriteMs < 1000)
            return;
        _lastTradeJournalSnapshotWriteMs = nowMs;

        try
        {
            TradeDashboardSnapshot snapshot = BuildTradeDashboardSnapshot();
            System.Text.StringBuilder sb = new();
            sb.AppendLine("CHRIS DOM TRADE JOURNAL CURRENT");
            sb.AppendLine($"build={AppBuild}");
            sb.AppendLine($"symbol={snapshot.Symbol}");
            sb.AppendLine($"position={snapshot.Position}");
            sb.AppendLine($"average={snapshot.Average}");
            sb.AppendLine($"mark={snapshot.Mark}");
            sb.AppendLine($"openPnl={snapshot.OpenPnl}");
            sb.AppendLine($"closedPnl={snapshot.TotalPnl}");
            sb.AppendLine($"trades={snapshot.TradeCount}");
            sb.AppendLine($"winRate={snapshot.WinRate}");
            sb.AppendLine($"openOrders={snapshot.Orders.Count}");
            File.WriteAllText(TradeJournalCurrentPath, sb.ToString());
        }
        catch
        {
            // Snapshot is diagnostic only.
        }
    }

    private void PruneOptimisticOrderMoves(long nowMs)
    {
        if (_optimisticOrderMoves.Count == 0)
            return;

        List<long>? expired = null;
        foreach (KeyValuePair<long, OptimisticOrderMove> kv
            in _optimisticOrderMoves)
        {
            if (kv.Value.ExpiresUnixMs > nowMs)
                continue;
            expired ??= new List<long>();
            expired.Add(kv.Key);
        }

        if (expired == null)
            return;
        foreach (long orderId in expired)
            _optimisticOrderMoves.Remove(orderId);
    }

    private double OrderPriceWithOptimisticMove(long orderId,
        double sierraPrice, long nowMs)
    {
        if (!_optimisticOrderMoves.TryGetValue(orderId,
                out OptimisticOrderMove? optimistic))
        {
            return sierraPrice;
        }

        if (Math.Abs(sierraPrice - optimistic.Price) <= 0.0001)
        {
            _optimisticOrderMoves.Remove(orderId);
            return sierraPrice;
        }

        if (optimistic.ExpiresUnixMs <= nowMs)
        {
            _optimisticOrderMoves.Remove(orderId);
            return sierraPrice;
        }

        return optimistic.Price;
    }

    private void ApplyLocalOrderMove(long orderId, double price)
    {
        if (orderId <= 0 || price <= 0.0)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _optimisticOrderMoves[orderId] = new OptimisticOrderMove
        {
            Price = price,
            ExpiresUnixMs = nowMs + OptimisticOrderMoveHoldMs
        };

        if (_workingOrders.TryGetValue(orderId,
                out WorkingOrderMarker? marker))
        {
            marker.Price = price;
        }
        RefreshDepth();
    }

    private string CommandProbeText()
    {
        if (_commandAccessor == null || _statusAccessor == null)
            return " CMD offline";
        if (!string.IsNullOrWhiteSpace(_lastOrderBridgeStatus))
            return $" CMD {_lastProbeRoundTripMs:0.0}ms {_lastOrderBridgeStatus}";
        if (_lastProbeRoundTripMs >= 0.0)
            return $" CMD {_lastProbeRoundTripMs:0.0}ms";
        return _lastProbeStatus.Length > 0 ? $" {_lastProbeStatus}" : " CMD wait";
    }

    private bool RequireOrderBridgeArmed(string action)
    {
        if (IsLiteFollowerMode)
        {
            _lastOrderBridgeStatus = $"{action} blocked read-only";
            return false;
        }

        if (OrderArmToggle.IsChecked == true)
            return true;

        _lastOrderBridgeStatus = $"{action} blocked ARM off";
        return false;
    }

    private int CurrentOrderQuantity()
    {
        EnsureEntryCursorIsSelected();
        if (_selectedIndex < 0 || _selectedIndex >= _levels.Count)
            return 1;
        return Math.Max(1, _levels[_selectedIndex].Size);
    }

    private int CurrentTargetCommandValue()
    {
        if (!_ocoManagerEnabled)
            return 0;
        EnsureEntryCursorIsSelected();
        if (_selectedIndex < 0 || _selectedIndex >= _levels.Count)
            return 0;

        double target = _levels[_selectedIndex].ProfitTargetTicks;
        if (target <= 0.0)
            return 0;

        return Math.Clamp((int)Math.Round(target), 1, 10000);
    }

    private int CurrentStopCommandValue()
    {
        if (!_ocoManagerEnabled)
            return 0;
        return Math.Clamp((int)Math.Round(_stopPoints), 1, 10000);
    }

    private void SendLimitOrderAtPrice(bool isBuy, double price)
    {
        string side = isBuy ? "BUY" : "SELL";
        if (!RequireOrderBridgeArmed(side))
            return;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return;
        }

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        price = Math.Round(price / tickSize) * tickSize;
        bool isStopEntry = IsParentStopEntry(isBuy, price, tickSize);
        EnsureEntryCursorIsSelected();
        int qty = CurrentOrderQuantity();
        int targetValue = CurrentTargetCommandValue();
        int stopValue = CurrentStopCommandValue();
        ulong commandId = WriteBridgeCommand(isBuy ? CmdBuyLimit : CmdSellLimit,
            qty, price, targetValue, 0, 0.0, stopValue);
        if (commandId != 0)
        {
            _workingOrders[-(long)commandId] = new WorkingOrderMarker
            {
                OrderId = -(long)commandId,
                IsBuy = isBuy,
                Qty = qty,
                Price = price,
                IsAttached = false,
                IsLimit = !isStopEntry,
                IsDomBracket = false
            };
            string targetText = targetValue > 0 ? $" T{targetValue}" : "";
            string stopText = stopValue > 0 ? $" S{stopValue}" : "";
            string typeText = isStopEntry ? " STOP" : "";
            _lastOrderBridgeStatus = isBuy
                ? $"BUY{typeText} {qty}{targetText}{stopText} @{price:0.00}"
                : $"SELL{typeText} {qty}{targetText}{stopText} @{price:0.00}";
            Advance();
            RefreshDepth();
        }
    }

    private bool IsParentStopEntry(bool isBuy, double price, double tickSize)
    {
        if (isBuy)
            return _lastBookBid > 0.0 && price > _lastBookBid + tickSize * 0.25;
        return _lastBookAsk > 0.0 && price < _lastBookAsk - tickSize * 0.25;
    }

    private void SendSimBridgeOrder(bool isBuy)
    {
        if (!RequireOrderBridgeArmed(isBuy ? "BUY" : "SELL"))
            return;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return;
        }

        long nowTicks = Stopwatch.GetTimestamp();
        string modeText = _sierraGlobalSimulation ? "SIM" : "LIVE";
        if (_lastLiveButtonTimestamp != 0 && _lastLiveButtonWasBuy == isBuy)
        {
            double elapsedMs = (nowTicks - _lastLiveButtonTimestamp) * 1000.0
                / Stopwatch.Frequency;
            if (elapsedMs < LiveButtonDebounceMs)
            {
                _lastOrderBridgeStatus = isBuy
                    ? $"{modeText} BUY duplicate ignored"
                    : $"{modeText} SELL duplicate ignored";
                return;
            }
        }

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        double basePrice = isBuy && _lastBookBid > 0.0
            ? _lastBookBid
            : (!isBuy && _lastBookAsk > 0.0 ? _lastBookAsk : 0.0);
        if (basePrice <= 0.0)
        {
            _lastOrderBridgeStatus = "No bid/ask";
            return;
        }

        // Far from market by design, but close enough that Sierra accepts it.
        double price = isBuy
            ? basePrice - SimProbeOffsetPoints
            : basePrice + SimProbeOffsetPoints;
        price = Math.Round(price / tickSize) * tickSize;
        ulong commandId = WriteBridgeCommand(isBuy ? CmdBuyLimit : CmdSellLimit,
            1, price, 0);
        if (commandId != 0)
        {
            _lastLiveButtonTimestamp = nowTicks;
            _lastLiveButtonWasBuy = isBuy;
            _lastOrderBridgeStatus = isBuy
                ? $"{modeText} BUY sent @{price:0.00}"
                : $"{modeText} SELL sent @{price:0.00}";
        }
    }

    private bool SendBridgeControlCommand(uint action, int targetTicks,
        string sentText)
    {
        if (!RequireOrderBridgeArmed(sentText))
            return false;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return false;
        }

        ulong commandId = WriteBridgeCommand(action, 0, 0.0, targetTicks);
        if (commandId != 0)
        {
            _lastOrderBridgeStatus = sentText;
            return true;
        }

        return false;
    }

    private void SendFlattenAndResetSequence()
    {
        if (IsLiteFollowerMode)
        {
            _lastOrderBridgeStatus = "FLAT blocked read-only";
            RefreshUi();
            return;
        }

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "FLAT/CXL offline";
            RefreshUi();
            return;
        }

        ulong commandId = WriteBridgeCommand(CmdFlatten, 0, 0.0, 0,
            0, 0.0, 0, requireArm: false);
        if (commandId == 0)
        {
            RefreshUi();
            return;
        }

        ResetEntryCursorToFirstSelected();
        _lastOrderBridgeStatus = "FLAT/CXL sent - size reset";
        RefreshUi();
        Publish();
    }

    private void SendMoveOrderCommand(long orderId, double price)
    {
        if (TrySendMoveOrderCommand(orderId, price))
            _lastOrderBridgeStatus = $"MOVE #{orderId} -> {price:0.00}";
    }

    private bool TrySendMoveOrderCommand(long orderId, double price)
    {
        if (!RequireOrderBridgeArmed("MOVE"))
            return false;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return false;
        }

        ulong commandId = WriteBridgeCommand(CmdMoveOrder, 0, 0.0, 0,
            orderId, price);
        if (commandId == 0)
            return false;

        ApplyLocalOrderMove(orderId, price);
        return true;
    }

    private void SendCancelOrderCommand(long orderId)
    {
        if (!RequireOrderBridgeArmed("CANCEL"))
            return;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return;
        }

        ulong commandId = WriteBridgeCommand(CmdCancelOrder, 0, 0.0, 0,
            orderId, 0.0);
        if (commandId != 0)
        {
            _workingOrders.Remove(orderId);
            _optimisticOrderMoves.Remove(orderId);
            ResetEntryCursorToFirstSelected();
            _lastOrderBridgeStatus = $"CANCEL #{orderId} - size reset";
            RefreshUi();
            Publish();
            RefreshDepth();
        }
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        => HandleDomHotkey(e);

    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (!e.Handled)
            HandleDomHotkey(e);
    }

    private void HandleDomHotkey(KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.None)
            key = e.ImeProcessedKey;

        if (key == Key.Q)
        {
            if (!e.IsRepeat)
                ResetRunningDelta();
            e.Handled = true;
            return;
        }

        if (key == Key.W || key == Key.Home)
        {
            if (!e.IsRepeat)
                RecenterDepthLadder();
            e.Handled = true;
            return;
        }

        if (key == Key.E)
        {
            if (!e.IsRepeat)
            {
                bool shiftDown =
                    (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                if (shiftDown)
                    MoveScaleInStackToHoverPrice();
                else
                    MoveAttachedOrderToHoverPrice();
            }
            e.Handled = true;
            return;
        }

        if (key == Key.Space)
        {
            if (!e.IsRepeat)
                SendFlattenAndResetSequence();
            e.Handled = true;
            return;
        }

        bool controlDown = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool shiftDownForJournal =
            (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if (controlDown && shiftDownForJournal && key == Key.J)
        {
            if (!e.IsRepeat)
                ToggleTradeInsightsWindow();
            e.Handled = true;
            return;
        }

        if (controlDown && key == Key.I)
        {
            if (!e.IsRepeat)
                ToggleTradeInsightsWindow();
            e.Handled = true;
            return;
        }

        if (controlDown && key == Key.J)
        {
            if (!e.IsRepeat)
                ToggleTradeJournalWindow();
            e.Handled = true;
            return;
        }

        if (Keyboard.FocusedElement is TextBox)
            return;

        if (key == Key.M)
        {
            if (!e.IsRepeat)
                TogglePriceActionPanelMode();
            e.Handled = true;
            return;
        }

        if (controlDown && key == Key.Up)
        {
            if (!e.IsRepeat)
                MoveActiveRow(-1);
            e.Handled = true;
            return;
        }

        if (controlDown && key == Key.Down)
        {
            if (!e.IsRepeat)
                MoveActiveRow(1);
            e.Handled = true;
            return;
        }

        if (key == Key.B)
        {
            if (!e.IsRepeat)
                SendSimBridgeOrder(true);
            e.Handled = true;
            return;
        }

        if (key == Key.S)
        {
            if (!e.IsRepeat)
                SendSimBridgeOrder(false);
            e.Handled = true;
            return;
        }

        if (key == Key.A)
        {
            SendBridgeControlCommand(CmdMoveLimitsDown, -4,
                "MOVE down 4 ticks sent");
            e.Handled = true;
            return;
        }

        if (key == Key.D)
        {
            SendBridgeControlCommand(CmdMoveLimitsUp, 4,
                "MOVE up 4 ticks sent");
            e.Handled = true;
        }
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        ClearPlan();
    }

    private void ClearPlan()
    {
        if (IsLocked())
            return;
        foreach (SizeLevel level in _levels)
        {
            level.IsSelected = false;
            level.Times = 1;
            level.ProfitTargetTicks = 0;
        }
        _selectedIndex = 0;
        _activeSequencePosition = 0;
        _remainingForSelected = 1;
        CancelSuccessionHold();
        CancelTargetHold();
        ++_resetCommandId;
        ++_selectionCommandId;
        RefreshUi();
        Publish();
    }

    private void SaveDefaultButton_Click(object sender, RoutedEventArgs e)
    {
        SaveDefaultPlan();
    }

    private void MoveRowUpButton_Click(object sender, RoutedEventArgs e)
    {
        MoveActiveRow(-1);
    }

    private void MoveRowDownButton_Click(object sender, RoutedEventArgs e)
    {
        MoveActiveRow(1);
    }

    private void SaveDefaultPlan()
    {
        if (IsLocked())
            return;
        CancelSuccessionHold();
        CancelTargetHold();
        SaveDefaultSilently();
        Title = "CHRIS DOM - default saved";
        RefreshUi();
        Publish();
    }

    private void SimBuyProbeButton_Click(object sender, RoutedEventArgs e)
    {
        SendSimBridgeOrder(true);
        RefreshDepth();
    }

    private void SimSellProbeButton_Click(object sender, RoutedEventArgs e)
    {
        SendSimBridgeOrder(false);
        RefreshDepth();
    }

    private void SaveDefaultSilently()
    {
        if (IsLocked())
            return;
        try
        {
            SaveCurrentPlanAsDefault();
        }
        catch
        {
            // Keep the trading panel responsive even if the settings file is
            // temporarily unavailable.
        }
    }

    private void BuyCommandButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsLocked())
            return;
        _entryCommandSide = 1;
        ++_entryCommandId;
        Publish();
        Advance();
    }

    private void SellCommandButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsLocked())
            return;
        _entryCommandSide = -1;
        ++_entryCommandId;
        Publish();
        Advance();
    }

    private void TitleToggle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ToggleSizingLayout();
    }

    private void ToggleSizerPanelButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleSizerPanel();
    }

    private void ToggleSizerPanel()
    {
        _sizerPanelVisible = true;
        _sizerOptionsExpanded = true;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void ShowSizerPanel()
    {
        _sizerPanelVisible = true;
        _sizerOptionsExpanded = true;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void SizerCollapseButton_Click(object sender, RoutedEventArgs e)
    {
        _sizerPanelVisible = false;
        _sizerOptionsExpanded = false;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void SizerRestoreButton_Click(object sender, RoutedEventArgs e)
    {
        _sizerPanelVisible = true;
        _sizerOptionsExpanded = true;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void SizerOptionsButton_Click(object sender, RoutedEventArgs e)
    {
        _sizerPanelVisible = true;
        _sizerOptionsExpanded = !_sizerOptionsExpanded;
        UpdateSizerPanelVisibility();
    }

    private void CompactSizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;
        int size = ParseIntOr(button.Tag?.ToString() ?? "", 0);
        if (size > 0)
            SelectCompactPresetSize(size);
    }

    private void CloseSizerPopupButton_Click(object sender, RoutedEventArgs e)
    {
        SaveDefaultSilently();
        _sizerPanelVisible = true;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void SizerPopup_Closed(object? sender, EventArgs e)
    {
        SaveDefaultSilently();
        _sizerPanelVisible = true;
        UpdateSizerPanelVisibility();
        RefreshOptionCarousel();
    }

    private void CycleTicksPerRow()
    {
        _ticksPerRow = _ticksPerRow switch
        {
            1 => 2,
            2 => 4,
            4 => 8,
            _ => 1
        };
        TicksPerRowBox.Text = _ticksPerRow.ToString();
        _manualLadderCenter = 0.0;
        _ladderInitialized = false;
        _ladderRows = 0;
        RefreshDepth();
        ScheduleCenterDepthScroll();
    }

    private void ToggleMockTape()
    {
        _mockMarketMode = !_mockMarketMode;
        _forceMockRecentTapeOverlay = false;
        _manualLadderCenter = 0.0;
        _ladderInitialized = false;
        _ladderRows = 0;
        RefreshDepth();
    }

    private void TogglePositionSize()
    {
        _showPositionSize = !_showPositionSize;
        RefreshUi();
    }

    private void ToggleSizingLayout()
    {
        _narrowFiveWideMode = !_narrowFiveWideMode;
        RebuildLayoutForMode();
    }

    private void TicksPerRowBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        CommitTicksPerRow();
        e.Handled = true;
    }

    private void TicksPerRowBox_LostFocus(object sender, RoutedEventArgs e)
    {
        CommitTicksPerRow();
    }

    private void RangePointsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        CommitRangePoints();
        e.Handled = true;
    }

    private void RangePointsBox_LostFocus(object sender, RoutedEventArgs e)
    {
        CommitRangePoints();
    }

    private void ShowScaleRangeDialog()
    {
        Window dialog = new()
        {
            Title = "DOM Scale",
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = BrushFor("#11161D")
        };

        Grid root = new()
        {
            Margin = new Thickness(14)
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        TextBlock label = new()
        {
            Text = "Visible Range",
            Foreground = BrushFor("#DDE6F2"),
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 6)
        };
        Grid.SetRow(label, 0);
        root.Children.Add(label);

        TextBox input = new()
        {
            Width = 120,
            Height = 28,
            Text = _rangePoints.ToString("0.##"),
            TextAlignment = TextAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = BrushFor("#050505"),
            Foreground = BrushFor("#FFFFFF"),
            BorderBrush = BrushFor("#3A4655"),
            BorderThickness = new Thickness(1),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        Grid.SetRow(input, 1);
        root.Children.Add(input);

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Button submit = new()
        {
            Content = "Submit",
            Width = 72,
            Height = 26,
            Margin = new Thickness(0, 0, 6, 0),
            FontWeight = FontWeights.Bold
        };
        Button cancel = new()
        {
            Content = "Cancel",
            Width = 66,
            Height = 26
        };
        buttons.Children.Add(submit);
        buttons.Children.Add(cancel);
        Grid.SetRow(buttons, 2);
        root.Children.Add(buttons);

        void Submit()
        {
            if (!double.TryParse(input.Text, out double value))
            {
                input.SelectAll();
                input.Focus();
                return;
            }

            ApplyRangePoints(value, resetLadder: true);
            dialog.DialogResult = true;
            dialog.Close();
        }

        submit.Click += (_, _) => Submit();
        cancel.Click += (_, _) => dialog.Close();
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Submit();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                dialog.Close();
                e.Handled = true;
            }
        };

        dialog.Content = root;
        dialog.Loaded += (_, _) =>
        {
            input.Focus();
            input.SelectAll();
        };
        dialog.ShowDialog();
    }

    private void StopPointsBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        CommitStopPoints();
        e.Handled = true;
    }

    private void StopPointsBox_LostFocus(object sender, RoutedEventArgs e)
    {
        CommitStopPoints();
    }

    private void OcoEnableToggle_Checked(object sender, RoutedEventArgs e)
    {
        _ocoManagerEnabled = true;
        RefreshOcoManagerUi();
    }

    private void OcoEnableToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        _ocoManagerEnabled = false;
        RefreshOcoManagerUi();
    }

    private void OcoManualModeButton_Click(object sender, RoutedEventArgs e)
    {
        SetOcoMode("STOP");
    }

    private void OcoFixedModeButton_Click(object sender, RoutedEventArgs e)
    {
        SetOcoMode("BRKT");
    }

    private void OcoMultiModeButton_Click(object sender, RoutedEventArgs e)
    {
        SetOcoMode("MULTI");
    }

    private void OcoPresetNoneButton_Click(object sender, RoutedEventArgs e)
    {
        _ocoManagerEnabled = false;
        RefreshOcoManagerUi();
    }

    private void OcoPresetSixtyButton_Click(object sender, RoutedEventArgs e)
    {
        _ocoManagerEnabled = true;
        SetOcoMode("BRKT", refresh: false);
        _stopPoints = 60.0;
        if (StopPointsBox != null)
            StopPointsBox.Text = "60";
        if (_selectedIndex >= 0 && _selectedIndex < _levels.Count)
            SetTarget(_selectedIndex, 60.0);
        RefreshUi();
        Publish();
    }

    private void OcoPresetSixtyStopButton_Click(object sender, RoutedEventArgs e)
    {
        _ocoManagerEnabled = true;
        SetOcoMode("STOP", refresh: false);
        _stopPoints = 60.0;
        if (StopPointsBox != null)
            StopPointsBox.Text = "60";
        RefreshUi();
        Publish();
    }

    private void OcoPresetSaveButton_Click(object sender, RoutedEventArgs e)
    {
        SaveOcoPresetSilently();
        _lastOrderBridgeStatus = "TEST OCO saved";
        RefreshOcoManagerUi();
    }

    private void CommitRangePoints()
    {
        if (!double.TryParse(RangePointsBox.Text, out double value))
            value = 50.0;
        ApplyRangePoints(value, resetLadder: true);
    }

    private void ApplyRangePoints(double value, bool resetLadder)
    {
        value = Math.Clamp(value, MinDomRangePoints, MaxDomRangePoints);
        _rangePoints = value;
        RangePointsBox.Text = value.ToString("0.##");
        if (TryGetRoundedMarketCenter(out double centerPrice))
        {
            _manualLadderCenter = centerPrice;
            _lastLadderCenter = centerPrice;
            _ladderInitialized = false;
            PublishFollowerRecenteredViewCommand(centerPrice);
        }
        else
        {
            MarkLeaderViewChanged();
            if (resetLadder)
                _manualLadderCenter = 0.0;
            _ladderInitialized = false;
        }
        if (resetLadder)
        {
            _ladderRows = 0;
        }
        RefreshDepth();
        ScheduleCenterDepthScroll();
    }

    private static double SnapRangeDragPoints(double value)
    {
        value = Math.Clamp(value, MinDomRangePoints, MaxDomRangePoints);
        double step = value < RangeDragSnapPoints ? 0.25 : RangeDragSnapPoints;
        double snapped = Math.Round(value / step, MidpointRounding.AwayFromZero)
            * step;
        return Math.Clamp(snapped, MinDomRangePoints, MaxDomRangePoints);
    }

    private double ClampDepthScrollOffset(double offset)
    {
        if (DepthScroll == null || !double.IsFinite(offset))
            return 0.0;
        DepthScroll.UpdateLayout();
        double maxOffset = Math.Max(0.0, DepthScroll.ScrollableHeight);
        return Math.Clamp(offset, 0.0, maxOffset);
    }

    private void CommitStopPoints()
    {
        if (!double.TryParse(StopPointsBox.Text, out double value))
            value = 10.0;
        value = Math.Clamp(value, 1.0, 150.0);
        _stopPoints = value;
        StopPointsBox.Text = value.ToString("0.##");
        RefreshOcoManagerUi();
    }

    private void OcoOption_Changed(object sender, RoutedEventArgs e)
    {
        RefreshOcoManagerUi();
    }

    private void OcoOptionTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        RefreshOcoManagerUi();
        e.Handled = true;
    }

    private void OcoOptionTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        RefreshOcoManagerUi();
    }

    private void SetOcoMode(string mode, bool refresh = true)
    {
        _ocoMode = NormalizeOcoMode(mode);
        if (refresh)
            RefreshOcoManagerUi();
    }

    private static string NormalizeOcoMode(string mode)
    {
        return mode switch
        {
            "STOP" or "MAN" => "STOP",
            "BRKT" or "FIX" => "BRKT",
            "MULTI" => "MULTI",
            _ => "STOP"
        };
    }

    private void RefreshOcoManagerUi()
    {
        if (OcoEnableToggle == null)
            return;

        if (OcoEnableToggle.IsChecked != _ocoManagerEnabled)
            OcoEnableToggle.IsChecked = _ocoManagerEnabled;

        OcoEnableToggle.Content = _ocoManagerEnabled ? "ON" : "OFF";
        OcoEnableToggle.Background = BrushFor(
            _ocoManagerEnabled ? "#25A77C" : "#44242A");
        OcoEnableToggle.Foreground = _ocoManagerEnabled
            ? BrushFor("#07130D") : Brushes.White;
        OcoEnableToggle.BorderBrush = BrushFor(
            _ocoManagerEnabled ? "#25A77C" : "#B05560");

        _ocoMode = NormalizeOcoMode(_ocoMode);
        StyleOcoModeButton(OcoManualModeButton, _ocoMode == "STOP");
        StyleOcoModeButton(OcoFixedModeButton, _ocoMode == "BRKT");
        StyleOcoModeButton(OcoMultiModeButton, _ocoMode == "MULTI");

        if (OcoStopModePanel == null
            || OcoBracketModePanel == null
            || OcoMultiModePanel == null
            || OcoBracketTargetText == null
            || OcoMultiStopText == null
            || OcoMultiTargetText == null)
        {
            return;
        }

        OcoStopModePanel.Visibility = _ocoMode == "STOP"
            ? Visibility.Visible : Visibility.Collapsed;
        OcoBracketModePanel.Visibility = _ocoMode == "BRKT"
            ? Visibility.Visible : Visibility.Collapsed;
        OcoMultiModePanel.Visibility = _ocoMode == "MULTI"
            ? Visibility.Visible : Visibility.Collapsed;

        if (OcoPreviewText == null)
            return;

        double target = _selectedIndex >= 0 && _selectedIndex < _levels.Count
            ? _levels[_selectedIndex].ProfitTargetTicks : 0.0;
        string targetText = target > 0.0 ? target.ToString("0.##") : "-";
        OcoBracketTargetText.Text = $"row {targetText}";
        OcoMultiStopText.Text = _stopPoints.ToString("0.##");
        OcoMultiTargetText.Text = targetText;
        string previewText = OcoPreviewTextForMode(targetText);
        OcoPreviewText.Text = _ocoManagerEnabled
            ? previewText
            : "OFF - no bracket sent";
        OcoPreviewText.Foreground = _ocoManagerEnabled
            ? BrushFor("#DDE6F2") : BrushFor("#8B94A6");
    }

    private void StyleOcoModeButton(Button? button, bool active)
    {
        if (button == null)
            return;
        button.Background = BrushFor(active ? "#25A77C" : "#292F3B");
        button.Foreground = active ? BrushFor("#07130D") : Brushes.White;
        button.BorderBrush = BrushFor(active ? "#25A77C" : "#333B4A");
    }

    private string OcoPreviewTextForMode(string targetText)
    {
        string beText = OcoBeText(OcoStopBeCombo, OcoStopBeAtBox,
            OcoStopBePlusBox);
        string trailText = OcoTrailText(OcoStopTrailCombo,
            OcoStopTrailAtBox, OcoStopTrailOffsetBox);

        if (_ocoMode == "STOP")
            return $"STOP {_stopPoints:0.##}  {beText}  {trailText}";

        if (_ocoMode == "MULTI")
        {
            string multiBe = OcoBeText(OcoMultiBeCombo, OcoStopBeAtBox,
                OcoStopBePlusBox);
            string multiTrail = ComboText(OcoMultiTrailCombo, "None");
            string reduce = OcoMultiReduceToggle?.IsChecked == true
                ? "reduce" : "no-reduce";
            return $"MULTI all  S{_stopPoints:0.##}/T{targetText}  "
                + $"{multiBe}  {multiTrail}  {reduce}";
        }

        string bracketBe = OcoBeText(OcoBracketBeCombo,
            OcoBracketBeAtBox, OcoBracketBePlusBox);
        string oco = OcoBracketOcoToggle?.IsChecked == true ? "OCO" : "no-OCO";
        return $"BRKT S{_stopPoints:0.##}/T{targetText}  {bracketBe}  {oco}";
    }

    private static string OcoBeText(ComboBox? combo, TextBox? atBox,
        TextBox? plusBox)
    {
        string mode = ComboText(combo, "Off");
        if (mode == "Off")
            return "BE off";

        string at = BoxText(atBox, "20");
        string plus = BoxText(plusBox, "2");
        return $"BE {mode}@{at}+{plus}";
    }

    private static string OcoTrailText(ComboBox? combo, TextBox? atBox,
        TextBox? offsetBox)
    {
        string mode = ComboText(combo, "Manual");
        if (mode == "Manual" || mode == "None")
            return $"Trail {mode}";

        return $"Trail {mode}@{BoxText(atBox, "30")}/"
            + $"{BoxText(offsetBox, "12")}";
    }

    private static string ComboText(ComboBox? combo, string fallback)
    {
        if (combo?.SelectedItem is ComboBoxItem item
            && item.Content != null)
        {
            return item.Content.ToString() ?? fallback;
        }
        return fallback;
    }

    private static string BoxText(TextBox? box, string fallback)
    {
        string? value = box?.Text;
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private void LoadSavedOcoPreset()
    {
        try
        {
            if (!File.Exists(OcoPresetPath))
                return;

            string[] lines = File.ReadAllLines(OcoPresetPath);
            foreach (string line in lines)
            {
                string[] parts = line.Split('=', 2);
                if (parts.Length != 2)
                    continue;

                if (parts[0] == "enabled")
                    _ocoManagerEnabled = ParseIntOr(parts[1], 1) != 0;
                else if (parts[0] == "mode")
                    _ocoMode = NormalizeOcoMode(parts[1]);
                else if (parts[0] == "stop")
                    _stopPoints = Math.Clamp(ParseDoubleOr(parts[1], 10.0),
                        1.0, 150.0);
            }
            if (StopPointsBox != null)
                StopPointsBox.Text = _stopPoints.ToString("0.##");
        }
        catch
        {
        }
    }

    private void SaveOcoPresetSilently()
    {
        try
        {
            Directory.CreateDirectory(SettingsDirectory);
            File.WriteAllLines(OcoPresetPath, new[]
            {
                $"enabled={(_ocoManagerEnabled ? 1 : 0)}",
                $"mode={_ocoMode}",
                $"stop={_stopPoints:0.##}"
            });
        }
        catch
        {
        }
    }

    private void DepthGrid_RangeDragStart(object sender, MouseButtonEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
            return;

        _rangeDragActive = true;
        _rangeDragStartScreenY = PointToScreen(e.GetPosition(this)).Y;
        _rangeDragStartPoints = _rangePoints;
        _rangeDragLastPaintTimestamp = 0;
        _rangeDragLastPaintPoints = _rangePoints;
        ShowRangeDragPopup(_rangePoints, e.GetPosition(this));
        DepthGrid.CaptureMouse();
        e.Handled = true;
    }

    private void DepthGrid_RangeDragMove(object sender, MouseEventArgs e)
    {
        if (_orderCancelHoldActive && !_orderDragActive)
        {
            Point holdPoint = e.GetPosition(DepthGrid);
            if (Math.Abs(holdPoint.X - _orderCancelHoldStartPoint.X) > 4.0
                || Math.Abs(holdPoint.Y - _orderCancelHoldStartPoint.Y) > 4.0)
            {
                CancelOrderCancelHold();
                _lastOrderBridgeStatus = "cancel hold moved";
                if (DepthGrid.IsMouseCaptured)
                    DepthGrid.ReleaseMouseCapture();
            }
            e.Handled = true;
            return;
        }

        if (_orderDragActive)
        {
            double price = PriceFromDepthPoint(e.GetPosition(DepthGrid));
            if (_orderCancelHoldActive)
            {
                Point dragPoint = e.GetPosition(DepthGrid);
                if (Math.Abs(dragPoint.X - _orderCancelHoldStartPoint.X) > 4.0
                    || Math.Abs(dragPoint.Y - _orderCancelHoldStartPoint.Y) > 4.0)
                {
                    CancelOrderCancelHold();
                }
            }
            if (price > 0.0)
            {
                if (_workingOrders.TryGetValue(_dragOrderId,
                        out WorkingOrderMarker? marker))
                {
                    marker.Price = price;
                    RefreshDepth();
                }
                MaybeSendLiveDragMove(price);
                _lastOrderBridgeStatus =
                    $"drag #{_dragOrderId} -> {price:0.00}";
            }
            e.Handled = true;
            return;
        }

        if (!_rangeDragActive)
            return;

        double screenY = PointToScreen(e.GetPosition(this)).Y;
        double dy = screenY - _rangeDragStartScreenY;
        double rawNext = _rangeDragStartPoints
            * Math.Exp(dy * RangeDragScalePerPixel);
        double next = SnapRangeDragPoints(rawNext);
        if (Math.Abs(next - _rangePoints) < 0.0001)
        {
            UpdateRangeDragPopup(_rangePoints, e.GetPosition(this));
            e.Handled = true;
            return;
        }

        _rangePoints = next;
        RangePointsBox.Text = next.ToString("0.##");
        UpdateRangeDragPopup(next, e.GetPosition(this));
        long now = Stopwatch.GetTimestamp();
        double elapsedMs = _rangeDragLastPaintTimestamp == 0
            ? double.MaxValue
            : (now - _rangeDragLastPaintTimestamp) * 1000.0
                / Stopwatch.Frequency;
        if (elapsedMs >= RangeDragRepaintMinMs
            || Math.Abs(next - _rangeDragLastPaintPoints)
                >= RangeDragSnapPoints)
        {
            _rangeDragLastPaintTimestamp = now;
            _rangeDragLastPaintPoints = next;
            if (TryGetRoundedMarketCenter(out double centerPrice))
            {
                _manualLadderCenter = centerPrice;
                _lastLadderCenter = centerPrice;
                _ladderInitialized = false;
                PublishFollowerRecenteredViewCommand(centerPrice);
            }
            else
            {
                MarkLeaderViewChanged();
                _ladderInitialized = false;
            }
            RefreshDepth();
            ScheduleCenterDepthScroll();
        }
        e.Handled = true;
    }

    private void DepthGrid_RangeDragEnd(object sender, MouseButtonEventArgs e)
    {
        if (_orderDragActive)
        {
            CancelOrderCancelHold();
            double price = PriceFromDepthPoint(e.GetPosition(DepthGrid));
            long orderId = _dragOrderId;
            bool moved = price > 0.0;
            _orderDragActive = false;
            _dragOrderId = 0;
            _dragLastSentTimestamp = 0;
            _dragOriginalPrice = 0.0;
            DepthGrid.ReleaseMouseCapture();

            if (orderId > 0 && moved
                && Math.Abs(price - _dragLastSentPrice) > 0.0001)
                SendMoveOrderCommand(orderId, price);
            e.Handled = true;
            return;
        }

        if (!_rangeDragActive)
            return;

        _rangeDragActive = false;
        HideRangeDragPopup();
        DepthGrid.ReleaseMouseCapture();
        if (TryGetRoundedMarketCenter(out double centerPrice))
        {
            _manualLadderCenter = centerPrice;
            _lastLadderCenter = centerPrice;
            _ladderInitialized = false;
            PublishFollowerRecenteredViewCommand(centerPrice);
        }
        else
        {
            MarkLeaderViewChanged();
            _ladderInitialized = false;
        }
        RefreshDepth();
        ScheduleCenterDepthScroll();
        e.Handled = true;
    }

    private void ShowRangeDragPopup(double rangePoints, Point windowPoint)
    {
        if (_rangeDragPopup == null || _rangeDragPopupText == null)
        {
            _rangeDragPopupText = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.Black,
                TextAlignment = TextAlignment.Center
            };
            Border shell = new()
            {
                Child = _rangeDragPopupText,
                Background = BrushFor("#11161D"),
                BorderBrush = BrushFor("#8BA3C7"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(12, 7, 12, 7),
                MinWidth = 122,
                Effect = null
            };
            _rangeDragPopup = new Popup
            {
                PlacementTarget = this,
                Placement = PlacementMode.Relative,
                AllowsTransparency = true,
                StaysOpen = true,
                Child = shell
            };
        }

        UpdateRangeDragPopup(rangePoints, windowPoint);
        _rangeDragPopup.IsOpen = true;
    }

    private void UpdateRangeDragPopup(double rangePoints, Point windowPoint)
    {
        if (_rangeDragPopupText == null || _rangeDragPopup == null)
            return;

        _rangeDragPopupText.Text =
            $"Visible Range\n{rangePoints:0.##} pts";
        _rangeDragPopup.HorizontalOffset = Math.Max(12.0, windowPoint.X + 18.0);
        _rangeDragPopup.VerticalOffset = Math.Max(12.0, windowPoint.Y - 42.0);
    }

    private void HideRangeDragPopup()
    {
        if (_rangeDragPopup != null)
            _rangeDragPopup.IsOpen = false;
    }

    private double PriceFromDepthPoint(Point point)
    {
        int row = RowFromDepthPoint(point);
        if (row < 0)
            return 0.0;
        return PriceAtRow(row);
    }

    private double PriceAtRow(int row)
    {
        if (row < 0 || row >= _ladderPrices.Count)
            return 0.0;
        return _ladderPrices[row];
    }

    private double CurrentMarketReferencePrice()
    {
        if (_lastBookBid > 0.0 && _lastBookAsk > 0.0)
            return (_lastBookBid + _lastBookAsk) * 0.5;
        if (_lastBookBid > 0.0)
            return _lastBookBid;
        if (_lastBookAsk > 0.0)
            return _lastBookAsk;
        return _lastLadderCenter;
    }

    private bool TryGetRoundedMarketCenter(out double centerPrice)
    {
        centerPrice = 0.0;
        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        double targetCenter = CurrentMarketReferencePrice();
        if (targetCenter <= 0.0 || !double.IsFinite(targetCenter)
            || tickSize <= 0.0)
        {
            return false;
        }

        centerPrice = RoundToTick(targetCenter, tickSize);
        return centerPrice > 0.0 && double.IsFinite(centerPrice);
    }

    private double HoverPrice()
    {
        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        if (_hoverPriceTick == long.MinValue || tickSize <= 0.0)
            return 0.0;
        return _hoverPriceTick * tickSize;
    }

    private void MoveScaleInStackToHoverPrice()
    {
        double price = HoverPrice();
        if (price <= 0.0)
        {
            _lastOrderBridgeStatus = "Shift+E needs cursor row";
            return;
        }

        if (!TryMoveScaleInStackToHoverPrice(price))
            _lastOrderBridgeStatus = "Shift+E no scale limits";
    }

    private void MoveAttachedOrderToHoverPrice()
    {
        double price = HoverPrice();
        if (price <= 0.0)
        {
            _lastOrderBridgeStatus = "E needs cursor row";
            return;
        }

        MoveAttachedOrderToPrice(price);
    }

    private bool TryMoveScaleInStackToHoverPrice(double anchorPrice)
    {
        bool? isBuySide = ResolveScaleInSide(anchorPrice);
        if (!isBuySide.HasValue)
            return false;

        List<WorkingOrderMarker> stack = new();
        foreach (WorkingOrderMarker marker in _workingOrders.Values)
        {
            if (marker.OrderId <= 0
                || marker.IsAttached
                || marker.IsDomBracket
                || !marker.IsLimit
                || marker.IsBuy != isBuySide.Value
                || marker.Price <= 0.0)
            {
                continue;
            }
            stack.Add(marker);
        }

        if (stack.Count == 0)
            return false;

        if (!RequireOrderBridgeArmed("E SCALE"))
            return true;

        if (_commandAccessor == null)
        {
            _lastOrderBridgeStatus = "CMD offline";
            return true;
        }

        stack.Sort((left, right) => isBuySide.Value
            ? right.Price.CompareTo(left.Price)
            : left.Price.CompareTo(right.Price));

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        double anchor = RoundToTick(anchorPrice, tickSize);
        double originalAnchor = RoundToTick(stack[0].Price, tickSize);
        double delta = anchor - originalAnchor;

        int sent = 0;
        bool blocked = false;
        foreach (WorkingOrderMarker marker in stack)
        {
            double currentPrice = RoundToTick(marker.Price, tickSize);
            double nextPrice = RoundToTick(currentPrice + delta, tickSize);
            if (nextPrice <= 0.0)
                continue;
            if (Math.Abs(nextPrice - currentPrice) < tickSize * 0.25)
                continue;

            ulong commandId = WriteBridgeCommand(CmdMoveOrder, 0, 0.0, 0,
                marker.OrderId, nextPrice);
            if (commandId == 0)
            {
                blocked = true;
                break;
            }

            ApplyLocalOrderMove(marker.OrderId, nextPrice);
            ++sent;
        }

        string side = isBuySide.Value ? "BUY" : "SELL";
        if (sent > 0)
        {
            _lastOrderBridgeStatus =
                $"E {side} scales {sent}/{stack.Count} -> {anchor:0.00}";
            RefreshDepth();
        }
        else if (!blocked)
        {
            _lastOrderBridgeStatus =
                $"E {side} scales already -> {anchor:0.00}";
        }
        return true;
    }

    private bool? ResolveScaleInSide(double anchorPrice)
    {
        if (_hoverColumnId is DomColumnId.Bid or DomColumnId.RecentBid)
            return true;
        if (_hoverColumnId is DomColumnId.Ask or DomColumnId.RecentAsk)
            return false;

        double reference = CurrentMarketReferencePrice();
        if (anchorPrice <= 0.0 || reference <= 0.0)
            return null;

        return anchorPrice < reference;
    }

    private void MoveAttachedOrderToPrice(double price)
    {
        double reference = CurrentMarketReferencePrice();
        if (reference <= 0.0)
        {
            _lastOrderBridgeStatus = "E needs market price";
            return;
        }

        if (_positionQty == 0)
        {
            _lastOrderBridgeStatus = "E needs open trade";
            return;
        }

        bool belowMarket = price < reference;
        bool exitIsBuy = _positionQty < 0;
        WorkingOrderMarker? best = null;
        double bestDistance = double.MaxValue;
        foreach (WorkingOrderMarker marker in _workingOrders.Values)
        {
            if (marker.OrderId <= 0
                || marker.Price <= 0.0
                || marker.IsBuy != exitIsBuy)
            {
                continue;
            }

            bool markerBelowMarket = marker.Price < reference;
            if (markerBelowMarket != belowMarket)
                continue;

            if (!marker.IsAttached && !marker.IsDomBracket)
            {
                // Manual exit orders are also allowed, but only when they are
                // on the same side of market as the mouse row and opposite the
                // current position. Same-side scale-ins are filtered above.
            }

            double distance = Math.Abs(marker.Price - price);
            if (distance < bestDistance)
            {
                best = marker;
                bestDistance = distance;
            }
        }

        if (best == null)
        {
            _lastOrderBridgeStatus = belowMarket
                ? "E no exit order below"
                : "E no exit order above";
            return;
        }

        SendMoveOrderCommand(best.OrderId, price);
    }

    private void MaybeSendLiveDragMove(double price)
    {
        if (_dragOrderId <= 0 || price <= 0.0)
            return;
        if (Math.Abs(price - _dragLastSentPrice) < 0.0001)
            return;

        long now = Stopwatch.GetTimestamp();
        if (_dragLastSentTimestamp != 0)
        {
            double elapsedMs = (now - _dragLastSentTimestamp) * 1000.0
                / Stopwatch.Frequency;
            if (elapsedMs < LiveDragMoveMinMs)
                return;
        }

        _dragLastSentPrice = price;
        _dragLastSentTimestamp = now;
        SendMoveOrderCommand(_dragOrderId, price);
    }

    private void DepthGrid_RangeMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            ScrollDepthLadderByWheelDelta(e.Delta);
            e.Handled = true;
            return;
        }

        double step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0
            ? 10.0 : RangeDragSnapPoints;
        double next = _rangePoints + (e.Delta > 0 ? -step : step);
        next = SnapRangeDragPoints(next);
        if (Math.Abs(next - _rangePoints) < 0.1)
            return;

        MarkLeaderViewChanged();
        ApplyRangePoints(next, resetLadder: false);
        e.Handled = true;
    }

    private void PriceActionCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DepthScroll == null)
            return;

        ScrollDepthLadderByWheelDelta(e.Delta);
        SchedulePriceActionScrollRefresh();
        e.Handled = true;
    }

    private void SchedulePriceActionScrollRefresh()
    {
        if (_priceActionScrollRefreshPending)
            return;

        _priceActionScrollRefreshPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _priceActionScrollRefreshPending = false;
            RefreshDepth();
        }), DispatcherPriority.Background);
    }

    private void ScrollDepthLadderByWheelDelta(double wheelDelta)
    {
        if (DepthScroll == null)
            return;

        DepthScroll.UpdateLayout();
        double maxOffset = Math.Max(0.0, DepthScroll.ScrollableHeight);
        double targetOffset = DepthScroll.VerticalOffset - wheelDelta * 0.35;
        if (targetOffset >= 0.0 && targetOffset <= maxOffset)
        {
            if (_lastLadderCenter > 0.0)
                _manualLadderCenter = _lastLadderCenter;
            DepthScroll.ScrollToVerticalOffset(targetOffset);
            MarkLeaderViewChanged();
            PublishScaleLinkFromVisibleDom(_lastBookSymbol, _lastBookTickSize,
                _lastLadderCenter);
            return;
        }

        double tickSize = _lastBookTickSize > 0.0 ? _lastBookTickSize : 0.25;
        double rowHeight = _ladderRowHeight > 0.0
            ? _ladderRowHeight : DefaultLadderRowHeight;
        if (tickSize <= 0.0 || rowHeight <= 0.0)
        {
            DepthScroll.ScrollToVerticalOffset(ClampDepthScrollOffset(
                targetOffset));
            return;
        }

        int direction = targetOffset < 0.0 ? 1 : -1;
        double overshoot = targetOffset < 0.0
            ? targetOffset : targetOffset - maxOffset;
        int rowTicks = Math.Max(1, _activeLadderRowTicks);
        int shiftRows = Math.Max(EdgeScrollRecenterRows,
            (int)Math.Ceiling(Math.Abs(overshoot) / rowHeight)
            + EdgeScrollRecenterRows);

        double baseCenter = _manualLadderCenter > 0.0
            ? _manualLadderCenter : _lastLadderCenter;
        if (baseCenter <= 0.0 || !double.IsFinite(baseCenter))
            baseCenter = CurrentMarketReferencePrice();
        if (baseCenter <= 0.0 || !double.IsFinite(baseCenter))
            baseCenter = tickSize;

        _manualLadderCenter = Math.Max(tickSize,
            baseCenter + direction * shiftRows * rowTicks * tickSize);
        MarkLeaderViewChanged();
        RefreshDepth();

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (DepthScroll == null)
                return;

            DepthScroll.UpdateLayout();
            double refreshedMax = Math.Max(0.0, DepthScroll.ScrollableHeight);
            double refreshedOffset = targetOffset < 0.0
                ? shiftRows * rowHeight + overshoot
                : refreshedMax - shiftRows * rowHeight + overshoot;
            DepthScroll.ScrollToVerticalOffset(ClampDepthScrollOffset(
                refreshedOffset));
            PublishScaleLinkFromVisibleDom(_lastBookSymbol, _lastBookTickSize,
                _lastLadderCenter);
            SchedulePriceActionScrollRefresh();
        }), DispatcherPriority.Background);
    }

    private void RecenterDepthLadder(bool publishFollowerCommand = true)
    {
        if (TryGetRoundedMarketCenter(out double centerPrice))
        {
            _manualLadderCenter = centerPrice;
            _lastLadderCenter = centerPrice;
            _ladderInitialized = true;
            _lastOrderBridgeStatus = $"CENTER {_manualLadderCenter:0.00}";
            if (publishFollowerCommand && !IsLiteFollowerMode)
                PublishFollowerRecenteredViewCommand(_manualLadderCenter);
        }
        else
        {
            _leaderFollowerCenterSnapshotActive = false;
            _manualLadderCenter = 0.0;
            _ladderInitialized = false;
            _lastOrderBridgeStatus = "CENTER waiting";
        }

        RefreshDepth();
        ScheduleCenterDepthScroll();
    }

    private void ScheduleCenterDepthScroll()
    {
        ScheduleDepthScrollToCenterRow(_ladderRows / 2.0);
    }

    private void ScheduleDepthScrollToCenterRow(double centerRow)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (DepthScroll == null || _ladderRows <= 0
                || _ladderRowHeight <= 0.0
                || !double.IsFinite(centerRow))
            {
                return;
            }

            double targetOffset = ClampDepthScrollOffset(
                centerRow * _ladderRowHeight
                - DepthScroll.ViewportHeight * 0.5);
            DepthScroll.ScrollToVerticalOffset(targetOffset);
            bool clearFollowerCenterSnapshot =
                _leaderFollowerCenterSnapshotActive;
            RefreshDepth();
            if (clearFollowerCenterSnapshot)
                _leaderFollowerCenterSnapshotActive = false;
        }), DispatcherPriority.ApplicationIdle);
    }

    private void CommitTicksPerRow()
    {
        if (!int.TryParse(TicksPerRowBox.Text, out int value))
            value = 4;
        value = Math.Clamp(value, 1, 20);
        _ticksPerRow = value;
        TicksPerRowBox.Text = value.ToString();
        _manualLadderCenter = 0.0;
        _ladderInitialized = false;
        _ladderRows = 0;
        RefreshDepth();
        ScheduleCenterDepthScroll();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Back();
    private void Next_Click(object sender, RoutedEventArgs e) => Advance();

    private void Reset_Click(object sender, RoutedEventArgs e) => ResetSequence();

    private sealed class HeaderOption
    {
        public HeaderOption(string label, string toolTip, string color,
            Action action, string shortName, string largeImagePath,
            string smallImagePath)
        {
            Label = label;
            ToolTip = toolTip;
            Color = color;
            Action = action;
            ShortName = shortName;
            LargeImagePath = largeImagePath;
            SmallImagePath = smallImagePath;
        }

        public string Label { get; }
        public string ToolTip { get; }
        public string Color { get; }
        public Action Action { get; }
        public string ShortName { get; }
        public string LargeImagePath { get; }
        public string SmallImagePath { get; }
    }

    private sealed class DepthChangeEvent
    {
        public double Qty { get; set; }
        public long LastMs { get; set; }
        public long ExpiresMs { get; set; }
    }

    private sealed class SizeLevel
    {
        public int Size { get; set; }
        public bool IsSelected { get; set; }
        public int Times { get; set; }
        public double ProfitTargetTicks { get; set; }
    }
}
