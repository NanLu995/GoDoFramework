using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using GoDo;

#nullable enable

namespace GoDoFramework.Verification;

/// <summary>验证 Debugger 折叠状态、树状导航、布局与控制台交互。</summary>
public sealed partial class DebuggerOverlayRegression : Node
{
    /// <inheritdoc />
#if DEBUG
    public override async void _Ready()
#else
    public override void _Ready()
#endif
    {
        try
        {
#if DEBUG
            DebuggerOverlay overlay = GetNode<DebuggerOverlay>("/root/GoDoRuntime/GoDoDebugger");
            PanelContainer panel = overlay.GetNode<PanelContainer>("Panel");
            HBoxContainer header = overlay.GetNode<HBoxContainer>("Panel/Margin/VBox/Header");
            Button toggle = overlay.GetNode<Button>("Panel/Margin/VBox/Header/FpsButton");
            Label title = overlay.GetNode<Label>("Panel/Margin/VBox/Header/TitleLabel");
            Button reset = overlay.GetNode<Button>("Panel/Margin/VBox/Header/ResetLayoutButton");
            HSplitContainer body = overlay.GetNode<HSplitContainer>("Panel/Margin/VBox/Body");
            Tree navigation = overlay.GetNode<Tree>("Panel/Margin/VBox/Body/Navigation");
            HBoxContainer consoleToolbar =
                overlay.GetNode<HBoxContainer>("Panel/Margin/VBox/Body/Page/ConsoleToolbar");
            HBoxContainer consoleFilters =
                overlay.GetNode<HBoxContainer>("Panel/Margin/VBox/Body/Page/ConsoleFilters");
            HBoxContainer consolePagination =
                overlay.GetNode<HBoxContainer>("Panel/Margin/VBox/Body/Page/ConsolePagination");
            Button allFilter = consoleFilters.GetNode<Button>("All");
            Button debugFilter = consoleFilters.GetNode<Button>("Debug");
            Button infoFilter = consoleFilters.GetNode<Button>("Info");
            Button warningFilter = consoleFilters.GetNode<Button>("Warning");
            Button errorFilter = consoleFilters.GetNode<Button>("Error");
            Label pageStatus = consolePagination.GetNode<Label>("Status");
            Button fileLink = consolePagination.GetNode<Button>("FileLink");
            Button olderPage = consolePagination.GetNode<Button>("Older");
            Button newerPage = consolePagination.GetNode<Button>("Newer");
            Button latestPage = consolePagination.GetNode<Button>("Latest");
            ScrollContainer overviewDashboard =
                overlay.GetNode<ScrollContainer>("Panel/Margin/VBox/Body/Page/OverviewDashboard");
            Label overviewFps = overviewDashboard.GetNode<Label>("Content/StatusGrid/FpsCard/Content/Value");
            Label overviewWarnings =
                overviewDashboard.GetNode<Label>("Content/StatusGrid/WarningCard/Content/Value");
            Label overviewErrors =
                overviewDashboard.GetNode<Label>("Content/StatusGrid/ErrorCard/Content/Value");
            Button overviewWarningButton =
                overviewDashboard.GetNode<Button>("Content/StatusGrid/WarningCard");
            Button overviewErrorButton =
                overviewDashboard.GetNode<Button>("Content/StatusGrid/ErrorCard");
            Label overviewServices =
                overviewDashboard.GetNode<Label>("Content/MetricGrid/ServicesCard/Content/Value");
            Label overviewEventsDetail =
                overviewDashboard.GetNode<Label>("Content/MetricGrid/EventsCard/Content/Detail");
            Label overviewScene =
                overviewDashboard.GetNode<Label>("Content/MetricGrid/SceneCard/Content/Value");
            Label overviewAudio =
                overviewDashboard.GetNode<Label>("Content/ActivityGrid/AudioCard/Content/Value");
            Label overviewInput =
                overviewDashboard.GetNode<Label>("Content/ActivityGrid/InputCard/Content/Value");
            Label overviewScheduler =
                overviewDashboard.GetNode<Label>("Content/ActivityGrid/SchedulerCard/Content/Value");
            VBoxContainer systemDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/SystemDashboard");
            Label systemPlatform =
                systemDashboard.GetNode<Label>("Summary/PlatformCard/Content/Value");
            Label systemBuild =
                systemDashboard.GetNode<Label>("Summary/BuildCard/Content/Value");
            Label systemRenderer =
                systemDashboard.GetNode<Label>("Summary/RendererCard/Content/Value");
            Label systemUptime =
                systemDashboard.GetNode<Label>("Summary/UptimeCard/Content/Value");
            Tree systemDetails = systemDashboard.GetNode<Tree>("Details");
            VBoxContainer performanceDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/PerformanceDashboard");
            Label performanceFps =
                performanceDashboard.GetNode<Label>("Content/Summary/FpsCard/Content/Value");
            Label performanceProcess =
                performanceDashboard.GetNode<Label>("Content/Summary/ProcessCard/Content/Value");
            Label performancePhysics =
                performanceDashboard.GetNode<Label>("Content/Summary/PhysicsCard/Content/Value");
            Label performanceMemory =
                performanceDashboard.GetNode<Label>("Content/Summary/MemoryCard/Content/Value");
            Label performanceManagedMemory =
                performanceDashboard.GetNode<Label>("Content/Summary/ManagedMemoryCard/Content/Value");
            HBoxContainer performanceFrameLegend =
                performanceDashboard.GetNode<HBoxContainer>("Content/Trends/FramePanel/Content/Legend");
            HBoxContainer performanceMemoryLegend =
                performanceDashboard.GetNode<HBoxContainer>("Content/Trends/MemoryPanel/Content/Legend");
            ColorRect performanceProcessColor =
                performanceFrameLegend.GetNode<ColorRect>("ProcessColor");
            ColorRect performancePhysicsColor =
                performanceFrameLegend.GetNode<ColorRect>("PhysicsColor");
            ColorRect performanceEngineColor =
                performanceMemoryLegend.GetNode<ColorRect>("EngineColor");
            ColorRect performanceManagedColor =
                performanceMemoryLegend.GetNode<ColorRect>("ManagedColor");
            Label performanceEngineLegend =
                performanceMemoryLegend.GetNode<Label>("EngineLabel");
            Label performanceManagedLegend =
                performanceMemoryLegend.GetNode<Label>("ManagedLabel");
            Control performanceFrameGraph =
                performanceDashboard.GetNode<Control>("Content/Trends/FramePanel/Content/Graph");
            Control performanceMemoryGraph =
                performanceDashboard.GetNode<Control>("Content/Trends/MemoryPanel/Content/Graph");
            Tree performanceMetrics =
                performanceDashboard.GetNode<Tree>("Content/Metrics");
            VBoxContainer inputDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/InputDashboard");
            Label inputBackend =
                inputDashboard.GetNode<Label>("StatusGrid/BackendCard/Content/Value");
            Label inputFrame =
                inputDashboard.GetNode<Label>("StatusGrid/FrameCard/Content/Value");
            Label inputActions =
                inputDashboard.GetNode<Label>("StatusGrid/ActionsCard/Content/Value");
            Label inputRouterStatus = inputDashboard.GetNode<Label>("RouterStatus");
            Tree inputRouterScopesTree = inputDashboard.GetNode<Tree>("RouterScopeList");
            Tree inputContextsTree = inputDashboard.GetNode<Tree>("ContextList");
            Label inputActionHeader = inputDashboard.GetNode<Label>("ActionHeader");
            LineEdit inputActionsSearch = inputDashboard.GetNode<LineEdit>("ActionSearch");
            Label inputActionsMatchStatus = inputDashboard.GetNode<Label>("ActionMatchStatus");
            Tree inputActionsTree = inputDashboard.GetNode<Tree>("ActionList");
            ScrollContainer schedulerDashboard =
                overlay.GetNode<ScrollContainer>("Panel/Margin/VBox/Body/Page/SchedulerDashboard");
            ScrollContainer audioDashboard =
                overlay.GetNode<ScrollContainer>("Panel/Margin/VBox/Body/Page/AudioDashboard");
            Label audioBgmState =
                audioDashboard.GetNode<Label>("Content/PlaybackGrid/BgmStateCard/Content/Value");
            Label audioBgmStateDetail =
                audioDashboard.GetNode<Label>("Content/PlaybackGrid/BgmStateCard/Content/Detail");
            Label audioBgmResource =
                audioDashboard.GetNode<Label>("Content/BgmCard/Content/Value");
            Label audioSfx =
                audioDashboard.GetNode<Label>("Content/PlaybackGrid/SfxCard/Content/Value");
            Label audioSfxDetail =
                audioDashboard.GetNode<Label>("Content/PlaybackGrid/SfxCard/Content/Detail");
            Label audioMasterVolume =
                audioDashboard.GetNode<Label>("Content/VolumeGrid/MasterCard/Content/Value");
            Label audioBgmVolume =
                audioDashboard.GetNode<Label>("Content/VolumeGrid/BgmCard/Content/Value");
            Label audioSfxVolume =
                audioDashboard.GetNode<Label>("Content/VolumeGrid/SfxCard/Content/Value");
            VBoxContainer sceneDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/SceneDashboard");
            Label sceneCurrent =
                sceneDashboard.GetNode<Label>("Summary/CurrentCard/Content/Value");
            Label sceneNodes =
                sceneDashboard.GetNode<Label>("Summary/NodesCard/Content/Value");
            Label sceneState =
                sceneDashboard.GetNode<Label>("Summary/StateCard/Content/Value");
            Label sceneProgress =
                sceneDashboard.GetNode<Label>("Summary/ProgressCard/Content/Value");
            Tree sceneDetails = sceneDashboard.GetNode<Tree>("Details");
            VBoxContainer resourcesDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/ResourcesDashboard");
            Label resourcesActive =
                resourcesDashboard.GetNode<Label>("Summary/ActiveCard/Content/Value");
            Label resourcesRequests =
                resourcesDashboard.GetNode<Label>("Summary/RequestsCard/Content/Value");
            Label resourcesActiveStatus = resourcesDashboard.GetNode<Label>("ActiveStatus");
            Tree resourcesActiveTree = resourcesDashboard.GetNode<Tree>("ActiveList");
            Label resourcesHistoryStatus = resourcesDashboard.GetNode<Label>("HistoryStatus");
            Tree resourcesHistoryTree = resourcesDashboard.GetNode<Tree>("HistoryList");
            VBoxContainer poolDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/PoolDashboard");
            Label poolRegistered = poolDashboard.GetNode<Label>("Summary/RegisteredCard/Content/Value");
            Label poolIdle = poolDashboard.GetNode<Label>("Summary/IdleCard/Content/Value");
            Label poolActive = poolDashboard.GetNode<Label>("Summary/ActiveCard/Content/Value");
            Label poolStatus = poolDashboard.GetNode<Label>("Status");
            Tree poolTree = poolDashboard.GetNode<Tree>("PoolList");
            Label poolActiveRentalsStatus = poolDashboard.GetNode<Label>("ActiveRentalsStatus");
            Tree poolActiveRentals = poolDashboard.GetNode<Tree>("ActiveRentals");
            VBoxContainer dataTableDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/DataTableDashboard");
            Label dataTableLoaded =
                dataTableDashboard.GetNode<Label>("Summary/LoadedCard/Content/Value");
            Label dataTableTables =
                dataTableDashboard.GetNode<Label>("Summary/TablesCard/Content/Value");
            Label dataTableLoading =
                dataTableDashboard.GetNode<Label>("Summary/LoadingCard/Content/Value");
            Label dataTableFailed =
                dataTableDashboard.GetNode<Label>("Summary/FailedCard/Content/Value");
            Label dataTableDataSetStatus = dataTableDashboard.GetNode<Label>("DataSetStatus");
            Tree dataTableDataSetTree = dataTableDashboard.GetNode<Tree>("DataSetList");
            Label dataTableHistoryStatus = dataTableDashboard.GetNode<Label>("HistoryStatus");
            Tree dataTableHistoryTree = dataTableDashboard.GetNode<Tree>("HistoryList");
            VBoxContainer uiDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/UiDashboard");
            Label uiScene =
                uiDashboard.GetNode<Label>("Summary/SceneCard/Content/Value");
            Label uiView =
                uiDashboard.GetNode<Label>("Summary/ViewCard/Content/Value");
            Label uiModal =
                uiDashboard.GetNode<Label>("Summary/ModalCard/Content/Value");
            Label uiOverlay =
                uiDashboard.GetNode<Label>("Summary/OverlayCard/Content/Value");
            Label uiCurrent =
                uiDashboard.GetNode<Label>("Summary/CurrentCard/Content/Value");
            Label uiCurrentDetail =
                uiDashboard.GetNode<Label>("Summary/CurrentCard/Content/Detail");
            Label uiStackStatus = uiDashboard.GetNode<Label>("StackStatus");
            Tree uiStackTree = uiDashboard.GetNode<Tree>("StackList");
            VBoxContainer procedureDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/ProcedureDashboard");
            Label procedureCurrent =
                procedureDashboard.GetNode<Label>("Summary/CurrentCard/Content/Value");
            Label procedureCurrentTitle =
                procedureDashboard.GetNode<Label>("Summary/CurrentCard/Content/Title");
            Label procedureState =
                procedureDashboard.GetNode<Label>("Summary/StateCard/Content/Value");
            Label procedureStateTitle =
                procedureDashboard.GetNode<Label>("Summary/StateCard/Content/Title");
            Label procedurePending =
                procedureDashboard.GetNode<Label>("Summary/PendingCard/Content/Value");
            Label procedurePendingTitle =
                procedureDashboard.GetNode<Label>("Summary/PendingCard/Content/Title");
            Label procedureResult =
                procedureDashboard.GetNode<Label>("Summary/ResultCard/Content/Value");
            Label procedureResultTitle =
                procedureDashboard.GetNode<Label>("Summary/ResultCard/Content/Title");
            Tree procedureDetails = procedureDashboard.GetNode<Tree>("Details");
            VBoxContainer servicesDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/ServicesDashboard");
            LineEdit servicesSearch = servicesDashboard.GetNode<LineEdit>("Search");
            Label servicesContracts =
                servicesDashboard.GetNode<Label>("Summary/ContractsCard/Content/Value");
            Label servicesImplementations =
                servicesDashboard.GetNode<Label>("Summary/ImplementationsCard/Content/Value");
            Label servicesMatchStatus = servicesDashboard.GetNode<Label>("MatchStatus");
            Tree servicesTree = servicesDashboard.GetNode<Tree>("ServiceList");
            Label servicesSelectionDetail = servicesDashboard.GetNode<Label>("SelectionDetail");
            VBoxContainer eventsDashboard =
                overlay.GetNode<VBoxContainer>("Panel/Margin/VBox/Body/Page/EventsDashboard");
            LineEdit eventsSearch = eventsDashboard.GetNode<LineEdit>("Search");
            Label eventsTypes =
                eventsDashboard.GetNode<Label>("Summary/TypesCard/Content/Value");
            Label eventsListeners =
                eventsDashboard.GetNode<Label>("Summary/ListenersCard/Content/Value");
            Label eventsMatchStatus = eventsDashboard.GetNode<Label>("MatchStatus");
            Tree eventsTree = eventsDashboard.GetNode<Tree>("EventList");
            Label eventsSelectionDetail = eventsDashboard.GetNode<Label>("SelectionDetail");
            Label eventsListenerSourcesStatus =
                eventsDashboard.GetNode<Label>("ListenerSourcesStatus");
            Tree eventsListenerSources = eventsDashboard.GetNode<Tree>("ListenerSources");
            Label schedulerActive =
                schedulerDashboard.GetNode<Label>("Content/StatusGrid/ActiveCard/Content/Value");
            Label schedulerPaused =
                schedulerDashboard.GetNode<Label>("Content/StatusGrid/PausedCard/Content/Value");
            Label schedulerRepeating =
                schedulerDashboard.GetNode<Label>("Content/StatusGrid/RepeatingCard/Content/Value");
            Label schedulerNext =
                schedulerDashboard.GetNode<Label>("Content/StatusGrid/NextCard/Content/Value");
            Label schedulerProcessGame =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/ProcessCard/Content/Clocks/Game/Value");
            Label schedulerProcessUnscaled =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/ProcessCard/Content/Clocks/Unscaled/Value");
            Label schedulerProcessReal =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/ProcessCard/Content/Clocks/Real/Value");
            Label schedulerProcessDispatch =
                schedulerDashboard.GetNode<Label>("Content/PhaseGrid/ProcessCard/Content/Dispatch/Value");
            Label schedulerPhysicsGame =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/PhysicsCard/Content/Clocks/Game/Value");
            Label schedulerPhysicsUnscaled =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/PhysicsCard/Content/Clocks/Unscaled/Value");
            Label schedulerPhysicsReal =
                schedulerDashboard.GetNode<Label>(
                    "Content/PhaseGrid/PhysicsCard/Content/Clocks/Real/Value");
            Label schedulerPhysicsDispatch =
                schedulerDashboard.GetNode<Label>("Content/PhaseGrid/PhysicsCard/Content/Dispatch/Value");
            Label schedulerCanceled =
                schedulerDashboard.GetNode<Label>("Content/LifetimeGrid/CanceledCard/Content/Value");
            Label schedulerOwnerCanceled =
                schedulerDashboard.GetNode<Label>("Content/LifetimeGrid/OwnerCard/Content/Value");
            Label schedulerFailed =
                schedulerDashboard.GetNode<Label>("Content/LifetimeGrid/FailedCard/Content/Value");
            Label schedulerActiveTasksStatus =
                schedulerDashboard.GetNode<Label>("Content/ActiveTasksStatus");
            Tree schedulerActiveTasks = schedulerDashboard.GetNode<Tree>("Content/ActiveTasks");
            Label schedulerRecentResultsStatus =
                schedulerDashboard.GetNode<Label>("Content/RecentResultsStatus");
            Tree schedulerRecentResults = schedulerDashboard.GetNode<Tree>("Content/RecentResults");
            LineEdit search =
                overlay.GetNode<LineEdit>("Panel/Margin/VBox/Body/Page/ConsoleToolbar/Search");
            Button pause =
                overlay.GetNode<Button>("Panel/Margin/VBox/Body/Page/ConsoleToolbar/Pause");
            Button copy =
                overlay.GetNode<Button>("Panel/Margin/VBox/Body/Page/ConsoleToolbar/Copy");
            RichTextLabel debuggerLabel =
                overlay.GetNode<RichTextLabel>("Panel/Margin/VBox/Body/Page/Content");
            VScrollBar consoleScrollBar = debuggerLabel.GetVScrollBar();
            HBoxContainer resizeRow =
                overlay.GetNode<HBoxContainer>("Panel/Margin/VBox/ResizeRow");
            Button resizeGrip = overlay.GetNode<Button>("Panel/Margin/VBox/ResizeRow/ResizeGrip");

            Assert(toggle.FocusMode == Control.FocusModeEnum.None &&
                navigation.FocusMode == Control.FocusModeEnum.None &&
                overviewDashboard.FocusMode == Control.FocusModeEnum.None &&
                overviewWarningButton.FocusMode == Control.FocusModeEnum.None &&
                overviewErrorButton.FocusMode == Control.FocusModeEnum.None &&
                systemDashboard.FocusMode == Control.FocusModeEnum.None &&
                systemDetails.FocusMode == Control.FocusModeEnum.None &&
                performanceDashboard.FocusMode == Control.FocusModeEnum.None &&
                performanceMetrics.FocusMode == Control.FocusModeEnum.None &&
                inputContextsTree.FocusMode == Control.FocusModeEnum.None &&
                inputActionsTree.FocusMode == Control.FocusModeEnum.None &&
                schedulerDashboard.FocusMode == Control.FocusModeEnum.None &&
                schedulerActiveTasks.FocusMode == Control.FocusModeEnum.None &&
                schedulerRecentResults.FocusMode == Control.FocusModeEnum.None &&
                audioDashboard.FocusMode == Control.FocusModeEnum.None &&
                sceneDetails.FocusMode == Control.FocusModeEnum.None &&
                resourcesActiveTree.FocusMode == Control.FocusModeEnum.None &&
                resourcesHistoryTree.FocusMode == Control.FocusModeEnum.None &&
                poolTree.FocusMode == Control.FocusModeEnum.None &&
                poolActiveRentals.FocusMode == Control.FocusModeEnum.None &&
                dataTableDataSetTree.FocusMode == Control.FocusModeEnum.None &&
                dataTableHistoryTree.FocusMode == Control.FocusModeEnum.None &&
                uiStackTree.FocusMode == Control.FocusModeEnum.None &&
                procedureDetails.FocusMode == Control.FocusModeEnum.None &&
                servicesTree.FocusMode == Control.FocusModeEnum.None &&
                eventsTree.FocusMode == Control.FocusModeEnum.None &&
                eventsListenerSources.FocusMode == Control.FocusModeEnum.None &&
                debuggerLabel.FocusMode == Control.FocusModeEnum.None &&
                allFilter.FocusMode == Control.FocusModeEnum.None &&
                debugFilter.FocusMode == Control.FocusModeEnum.None &&
                infoFilter.FocusMode == Control.FocusModeEnum.None &&
                warningFilter.FocusMode == Control.FocusModeEnum.None &&
                errorFilter.FocusMode == Control.FocusModeEnum.None &&
                olderPage.FocusMode == Control.FocusModeEnum.None &&
                newerPage.FocusMode == Control.FocusModeEnum.None &&
                latestPage.FocusMode == Control.FocusModeEnum.None &&
                pause.FocusMode == Control.FocusModeEnum.None &&
                copy.FocusMode == Control.FocusModeEnum.None &&
                reset.FocusMode == Control.FocusModeEnum.None &&
                resizeGrip.FocusMode == Control.FocusModeEnum.None &&
                search.FocusMode == Control.FocusModeEnum.Click &&
                inputActionsSearch.FocusMode == Control.FocusModeEnum.Click &&
                servicesSearch.FocusMode == Control.FocusModeEnum.Click &&
                eventsSearch.FocusMode == Control.FocusModeEnum.Click,
                $"Debugger 焦点策略错误：toggle={toggle.FocusMode}, navigation={navigation.FocusMode}, " +
                $"content={debuggerLabel.FocusMode}, pause={pause.FocusMode}, copy={copy.FocusMode}, " +
                $"reset={reset.FocusMode}, resize={resizeGrip.FocusMode}, search={search.FocusMode}");
            Assert(inputContextsTree.GetThemeFontSize("title_button_font_size") == 11 &&
                systemDetails.GetThemeFontSize("title_button_font_size") == 11 &&
                performanceMetrics.GetThemeFontSize("title_button_font_size") == 11 &&
                inputActionsTree.GetThemeFontSize("title_button_font_size") == 11 &&
                sceneDetails.GetThemeFontSize("title_button_font_size") == 11 &&
                resourcesActiveTree.GetThemeFontSize("title_button_font_size") == 11 &&
                resourcesHistoryTree.GetThemeFontSize("title_button_font_size") == 11 &&
                dataTableDataSetTree.GetThemeFontSize("title_button_font_size") == 11 &&
                dataTableHistoryTree.GetThemeFontSize("title_button_font_size") == 11 &&
                uiStackTree.GetThemeFontSize("title_button_font_size") == 11 &&
                procedureDetails.GetThemeFontSize("title_button_font_size") == 11 &&
                servicesTree.GetThemeFontSize("title_button_font_size") == 11 &&
                eventsTree.GetThemeFontSize("title_button_font_size") == 11 &&
                eventsListenerSources.GetThemeFontSize("title_button_font_size") == 11,
                "Debugger 表格表头字号没有统一为 11");
            Assert(!body.Visible && !title.Visible && !reset.Visible && !resizeRow.Visible,
                "Debugger 默认未折叠");
            Assert(toggle.SizeFlagsHorizontal == Control.SizeFlags.ShrinkBegin &&
                toggle.Text.StartsWith("FPS: ", StringComparison.Ordinal) &&
                !toggle.Text.Contains('W') &&
                !toggle.Text.Contains('E') &&
                toggle.GetThemeFontSize("font_size") == 16 &&
                toggle.GetThemeConstant("outline_size") == 1 &&
                toggle.CustomMinimumSize.X > 0f &&
                toggle.TooltipText == "点击展开；拖动移动" &&
                panel.Size == panel.GetCombinedMinimumSize(),
                "Debugger 折叠入口的 FPS 文本、字号或背景宽度错误");
            Vector2 defaultCompactPosition = panel.Position;
            EmitMouseButton(toggle, pressed: true);
            EmitMouseMotion(toggle, new Vector2(4f, 0f));
            Assert(panel.Position == defaultCompactPosition,
                "Debugger 折叠入口在拖动阈值内发生移动");
            EmitMouseMotion(toggle, new Vector2(8f, 10f));
            EmitMouseButton(toggle, pressed: false);
            Assert(!body.Visible && panel.Position != defaultCompactPosition,
                "Debugger 折叠入口未响应鼠标拖动，或拖动后错误展开");
            reset.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(panel.Position == new Vector2(12f, 12f),
                "Debugger 折叠入口重置位置错误");
            EmitMouseTap(toggle);
            Assert(body.Visible && navigation.Visible && title.Visible && reset.Visible &&
                resizeRow.Visible && resizeGrip.Visible,
                "Debugger 点击后未展开");
            Assert(toggle.SizeFlagsHorizontal == Control.SizeFlags.ShrinkBegin &&
                toggle.Text.StartsWith("FPS: ", StringComparison.Ordinal) &&
                !toggle.Text.Contains('W') &&
                !toggle.Text.Contains('E'),
                "Debugger 展开后 FPS 状态没有恢复紧凑显示");
            Assert(resizeGrip.Text == "拖动调整大小 ↘" &&
                resizeGrip.CustomMinimumSize.X >= 120f,
                "Debugger 整体缩放入口不够明显");

            TreeItem root = navigation.GetRoot();
            Assert(root.GetChildCount() == 7, "Debugger 一级分类数量错误");
            TreeItem overview = root.GetFirstChild();
            TreeItem system = overview.GetNext();
            TreeItem performance = system.GetNext();
            TreeItem console = performance.GetNext();
            TreeItem runtime = console.GetNext();
            TreeItem executionFlow = runtime.GetNext();
            TreeItem framework = executionFlow.GetNext();
            Assert(overview.GetText(0) == "概览" &&
                system.GetText(0) == "系统" &&
                performance.GetText(0) == "性能" &&
                console.GetText(0) == "控制台" &&
                runtime.GetText(0) == "运行时" &&
                executionFlow.GetText(0) == "运行链路" &&
                framework.GetText(0) == "框架",
                "Debugger 树状分类错误");
            Assert(overviewDashboard.Visible && !debuggerLabel.Visible,
                "Overview 没有切换到结构化仪表盘");
            Assert(overviewFps.Text.Length > 0 &&
                int.TryParse(overviewWarnings.Text, out _) &&
                int.TryParse(overviewErrors.Text, out _) &&
                int.TryParse(overviewServices.Text, out int serviceCount) &&
                serviceCount > 0,
                "Overview 顶部状态或服务指标未刷新");
            Assert(overviewEventsDetail.Text.Contains("监听器", StringComparison.Ordinal) &&
                overviewScene.Text.Length > 0 &&
                overviewAudio.Text.Length > 0 &&
                overviewInput.Text.Length > 0 &&
                overviewScheduler.Text.Length > 0,
                "Overview 框架或活动指标未完整刷新");
            Assert(overviewWarningButton.MouseDefaultCursorShape == Control.CursorShape.PointingHand &&
                overviewErrorButton.MouseDefaultCursorShape == Control.CursorShape.PointingHand &&
                overviewWarningButton.Size.X > 0f &&
                overviewWarningButton.Size.Y >= 58f &&
                overviewErrorButton.Size.X > 0f &&
                overviewErrorButton.Size.Y >= 58f &&
                overviewWarningButton.TooltipText.Contains("Warning", StringComparison.Ordinal) &&
                overviewErrorButton.TooltipText.Contains("Error/Fatal", StringComparison.Ordinal),
                "Overview Warning/Error 卡片缺少点击提示");

            search.Text = "旧搜索";
            pause.EmitSignal(BaseButton.SignalName.Pressed);
            overviewWarningButton.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(title.Text == "控制台" &&
                navigation.GetSelected() == console &&
                debuggerLabel.Visible &&
                search.Text.Length == 0 &&
                warningFilter.ButtonPressed &&
                !allFilter.ButtonPressed &&
                !debugFilter.ButtonPressed &&
                !infoFilter.ButtonPressed &&
                !errorFilter.ButtonPressed &&
                pause.Text == "继续",
                "Overview Warning 卡片没有跳转控制台、清空搜索或独显 Warning");
            pause.EmitSignal(BaseButton.SignalName.Pressed);
            SelectNavigationItem(navigation, overview);
            search.Text = "旧搜索";
            overviewErrorButton.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(title.Text == "控制台" &&
                navigation.GetSelected() == console &&
                search.Text.Length == 0 &&
                errorFilter.ButtonPressed &&
                !allFilter.ButtonPressed &&
                !debugFilter.ButtonPressed &&
                !infoFilter.ButtonPressed &&
                !warningFilter.ButtonPressed,
                "Overview Error 卡片没有跳转控制台、清空搜索或独显 Error");
            allFilter.EmitSignal(BaseButton.SignalName.Pressed);
            SelectNavigationItem(navigation, overview);

            SelectNavigationItem(navigation, system);
            overlay._Process(0.3d);
            Assert(title.Text == "系统" &&
                systemDashboard.Visible &&
                !debuggerLabel.Visible &&
                systemPlatform.Text.Length > 0 &&
                systemBuild.Text == "Debug" &&
                systemRenderer.Text.Length > 0 &&
                !systemRenderer.Text.Contains('_') &&
                systemUptime.Text.Contains(':') &&
                systemDetails.GetRoot()?.GetChildCount() == 4,
                "System 结构化诊断页没有完整显示环境摘要与分组详情");
            TreeItem systemRuntimeGroup = systemDetails.GetRoot()!.GetFirstChild();
            TreeItem systemPlatformGroup = systemRuntimeGroup.GetNext();
            TreeItem systemWindowGroup = systemPlatformGroup.GetNext();
            TreeItem systemRenderingGroup = systemWindowGroup.GetNext();
            Assert(systemRuntimeGroup.GetChildCount() == 5 &&
                systemPlatformGroup.GetChildCount() == 3 &&
                systemWindowGroup.GetChildCount() == 5 &&
                systemRenderingGroup.GetChildCount() == 5,
                "System 运行时、平台、窗口或渲染信息分组不完整");

            SelectNavigationItem(navigation, performance);
            overlay._Process(0.3d);
            Assert(title.Text == "性能" &&
                performanceDashboard.Visible &&
                !debuggerLabel.Visible &&
                int.TryParse(performanceFps.Text, out _) &&
                performanceProcess.Text.EndsWith(" ms", StringComparison.Ordinal) &&
                performancePhysics.Text.EndsWith(" ms", StringComparison.Ordinal) &&
                performanceMemory.Text.Length > 2 &&
                performanceManagedMemory.Text.Length > 2 &&
                performanceProcessColor.Color == new Color(0.31f, 0.68f, 1f) &&
                performancePhysicsColor.Color == new Color(0.65f, 0.49f, 1f) &&
                performanceEngineColor.Color == new Color(0.24f, 0.82f, 0.65f) &&
                performanceManagedColor.Color == new Color(1f, 0.68f, 0.28f) &&
                performanceEngineLegend.Text == "Godot 引擎内存" &&
                performanceManagedLegend.Text == ".NET 托管堆" &&
                performanceFrameGraph.CustomMinimumSize.Y >= 70f &&
                performanceMemoryGraph.CustomMinimumSize.Y >= 70f &&
                performanceMetrics.CustomMinimumSize.Y <= 160f &&
                performanceMetrics.GetRoot()?.GetChildCount() == 6,
                "Performance 结构化诊断页没有完整显示摘要、趋势与分组指标");
            TreeItem firstPerformanceMetric =
                performanceMetrics.GetRoot()!.GetFirstChild().GetFirstChild();
            Assert(firstPerformanceMetric.GetTextAlignment(1) == HorizontalAlignment.Left &&
                firstPerformanceMetric.GetTextAlignment(2) == HorizontalAlignment.Right &&
                firstPerformanceMetric.GetTextAlignment(3) == HorizontalAlignment.Left,
                "Performance 指标、数值和说明没有按规则对齐");

            TreeItem scenePage = runtime.GetFirstChild().GetNext().GetNext().GetNext();
            TreeItem resourcesPage = scenePage.GetNext();
            TreeItem poolPage = resourcesPage.GetNext();
            TreeItem pageAfterPool = poolPage.GetNext();
            bool hasEcsPage = pageAfterPool.GetText(0) == "ECS";
            Assert(runtime.GetChildCount() == (hasEcsPage ? 10 : 9), "运行时二级页面错误");
            TreeItem dataTablePage = hasEcsPage ? pageAfterPool.GetNext() : pageAfterPool;
            TreeItem uiPage = dataTablePage.GetNext();
            TreeItem procedurePage = uiPage.GetNext();
            SelectNavigationItem(navigation, scenePage);
            Assert(title.Text == "Scene" &&
                sceneDashboard.Visible &&
                !debuggerLabel.Visible &&
                sceneCurrent.Text.Length > 0 &&
                int.TryParse(sceneNodes.Text, out int sceneNodeCount) &&
                sceneNodeCount > 0 &&
                sceneState.Text.Length > 0 &&
                sceneProgress.Text.EndsWith('%') &&
                sceneDetails.GetRoot()?.GetChildCount() >= 8 &&
                GetDetailValue(sceneDetails, "当前阶段") == "空闲" &&
                GetDetailValue(sceneDetails, "当前耗时") == "—" &&
                GetDetailValue(sceneDetails, "最近结果") == "—" &&
                GetDetailValue(sceneDetails, "最近耗时") == "—",
                "Scene 结构化诊断页没有完整显示场景摘要与切换状态");
            SelectNavigationItem(navigation, resourcesPage);
            Assert(title.Text == "Resources" &&
                resourcesDashboard.Visible &&
                !debuggerLabel.Visible &&
                int.TryParse(resourcesActive.Text, out _) &&
                resourcesRequests.Text.Contains(" / ", StringComparison.Ordinal) &&
                resourcesActiveStatus.Text.StartsWith("当前请求 ", StringComparison.Ordinal) &&
                resourcesActiveTree.Columns == 6 &&
                resourcesActiveTree.GetColumnTitle(5) == "存活" &&
                resourcesActiveTree.GetRoot() is not null &&
                resourcesHistoryStatus.Text.StartsWith("最近请求 ", StringComparison.Ordinal) &&
                resourcesHistoryTree.GetRoot() is not null,
                "Resources 结构化诊断页没有完整显示请求统计与历史");
            SelectNavigationItem(navigation, poolPage);
            Assert(title.Text == "Pool" &&
                poolDashboard.Visible &&
                !debuggerLabel.Visible &&
                int.TryParse(poolRegistered.Text, out int registeredPoolCount) && registeredPoolCount > 0 &&
                int.TryParse(poolIdle.Text, out _) &&
                int.TryParse(poolActive.Text, out _) &&
                poolStatus.Text.Contains("Debug 注册", StringComparison.Ordinal) &&
                poolTree.GetRoot()?.GetChildCount() == registeredPoolCount,
                "Pool 结构化诊断页没有完整渲染登记池汇总");

            PackedScene poolDiagnosticScene = GD.Load<PackedScene>(
                "res://Verification/Automated/PoolRegressionNode.tscn");
            using (var diagnosticPool =
                new NodePool<PoolRegressionNode>(poolDiagnosticScene, idleCapacity: 1))
            {
                PoolRegressionNode rentedNode = diagnosticPool.Acquire(this);
                SelectNavigationItem(navigation, poolPage);
                TreeItem? rentalItem = FindTreeItemContaining(
                    poolActiveRentals,
                    1,
                    rentedNode.GetInstanceId().ToString());
                Assert(poolActiveRentalsStatus.Text == "活动租借 1 / 上限 64" &&
                    rentalItem is not null &&
                    rentalItem.GetText(0) == nameof(PoolRegressionNode) &&
                    rentalItem.GetText(1).Contains(rentedNode.Name.ToString(), StringComparison.Ordinal) &&
                    rentalItem.GetText(2).Contains(Name.ToString(), StringComparison.Ordinal) &&
                    rentalItem.GetText(3) == "活动" &&
                    rentalItem.GetText(4).EndsWith(" ms", StringComparison.Ordinal) &&
                    rentalItem.GetTooltipText(0).Contains("PoolRegressionNode.tscn", StringComparison.Ordinal) &&
                    rentalItem.GetTooltipText(2).Contains(Name.ToString(), StringComparison.Ordinal),
                    "Pool 活动租借没有显示节点、挂载位置、状态、时长与路径证据");

                diagnosticPool.Release(rentedNode);
                SelectNavigationItem(navigation, poolPage);
                Assert(poolActiveRentalsStatus.Text == "活动租借 0 / 上限 64" &&
                    poolActiveRentals.GetRoot()?.GetChildCount() == 0,
                    "Pool Release 后活动租借诊断仍残留节点");
            }
            SelectNavigationItem(navigation, dataTablePage);
            Assert(title.Text == "DataTable" &&
                dataTableDashboard.Visible &&
                !debuggerLabel.Visible &&
                dataTableLoaded.Text == "0" &&
                dataTableTables.Text == "0" &&
                dataTableLoading.Text == "0" &&
                dataTableFailed.Text == "0" &&
                dataTableDataSetStatus.Text == "当前数据集 0" &&
                dataTableDataSetTree.GetRoot() is not null &&
                dataTableHistoryTree.GetRoot() is not null,
                "DataTable 空状态诊断页没有完整渲染");

            IDataTableService originalDataTable = Services.Get<IDataTableService>();
            var loadingDataSet = new DataTableSetDefinition(
                "debugger.loading",
                2,
                1,
                new DataTableDefinition[]
                {
                    new("First", "first.gdtb", _ => new object()),
                    new("Second", "second.gdtb", _ => new object()),
                });
            Task activeDataTableLoad = originalDataTable.LoadAsync(
                loadingDataSet,
                "res://Verification/Automated/Fixtures/DataTableService/LoadingManifest");
            Assert(!activeDataTableLoad.IsCompleted,
                "DataTable 多表加载没有暴露可观察的加载中状态");
            SelectNavigationItem(navigation, dataTablePage);
            TreeItem loadingDataSetItem =
                dataTableDataSetTree.GetRoot()?.GetFirstChild() ??
                throw new InvalidOperationException("DataTable 加载行不存在");
            Assert(dataTableLoading.Text == "1" &&
                loadingDataSetItem.GetText(3) == "50%" &&
                loadingDataSetItem.GetText(4).Contains("存活", StringComparison.Ordinal),
                "DataTable 加载中数量或表级进度没有显示");
            int unchangedLoadingVersion = ((DataTableService)originalDataTable).DebugVersion;
            string firstLoadingDetail = loadingDataSetItem.GetText(4);
            Thread.Sleep(5);
            overlay._Process(0.3d);
            Assert(((DataTableService)originalDataTable).DebugVersion == unchangedLoadingVersion &&
                loadingDataSetItem.GetText(4) != firstLoadingDetail,
                "DataTable 同版本刷新没有原地更新加载年龄");
            await activeDataTableLoad;
            SelectNavigationItem(navigation, dataTablePage);
            Assert(dataTableLoaded.Text == "1" &&
                dataTableTables.Text == "2" &&
                dataTableLoading.Text == "0" &&
                dataTableDataSetTree.GetRoot()?.GetFirstChild()?.GetChildCount() == 2 &&
                !dataTableDataSetTree.GetRoot()!.GetFirstChild()!.GetText(4)
                    .Contains("存活", StringComparison.Ordinal),
                "DataTable 已加载表清单没有完整显示");
            Assert(originalDataTable.Unload("debugger.loading"),
                "DataTable Debugger 回归无法卸载多表数据集");

            var emptyDataSet = new DataTableSetDefinition(
                "debugger.empty",
                2,
                1,
                Array.Empty<DataTableDefinition>());
            await originalDataTable.LoadAsync(
                emptyDataSet,
                "res://Verification/Automated/Fixtures/DataTableService/EmptyManifest");
            SelectNavigationItem(navigation, dataTablePage);
            Assert(dataTableLoaded.Text == "1" &&
                dataTableTables.Text == "0" &&
                dataTableDataSetTree.GetRoot()?.GetChildCount() == 1 &&
                dataTableHistoryStatus.Text.StartsWith("最近结果 3", StringComparison.Ordinal),
                "DataTable 已发布数据集没有显示在快照中");
            Assert(originalDataTable.Unload("debugger.empty"),
                "DataTable Debugger 回归无法卸载空数据集");

            try
            {
                await originalDataTable.LoadAsync(
                    new DataTableSetDefinition(
                        "game.base",
                        2,
                        1,
                        Array.Empty<DataTableDefinition>()),
                    "res://Verification/Automated/Fixtures/DataTableService/InvalidManifest");
                throw new InvalidOperationException("无效 DataTable Manifest 没有失败");
            }
            catch (DataTableLoadException)
            {
            }
            SelectNavigationItem(navigation, dataTablePage);
            Assert(dataTableLoaded.Text == "0" &&
                dataTableFailed.Text == "1" &&
                dataTableHistoryTree.GetRoot()?.GetChildCount() == 5,
                "DataTable 卸载或失败结果没有写入有界历史");

            Assert(Services.Unregister(originalDataTable), "DataTableService 测试注销失败");
            try
            {
                SelectNavigationItem(navigation, dataTablePage);
                Assert(dataTableLoaded.Text == "未注册" &&
                    dataTableTables.Text == "—" &&
                    dataTableDataSetTree.GetRoot() is null,
                    "DataTableService 未注册状态没有完整降级");

                var unsupportedDataTable = new UnsupportedDataTableService();
                Services.Register<IDataTableService>(unsupportedDataTable);
                SelectNavigationItem(navigation, dataTablePage);
                Assert(dataTableLoaded.Text == "不支持" &&
                    dataTableDataSetStatus.Text == "当前实现不支持 Debug 快照",
                    "DataTableService 非内置实现没有区分 Debug 快照能力");
                Assert(Services.Unregister<IDataTableService>(unsupportedDataTable),
                    "DataTableService 测试实现注销失败");
            }
            finally
            {
                if (!Services.TryGet<IDataTableService>(out _))
                    Services.Register(originalDataTable);
            }

            SelectNavigationItem(navigation, uiPage);
            Assert(title.Text == "UI" &&
                uiDashboard.Visible &&
                !debuggerLabel.Visible &&
                uiScene.Text == "0" &&
                uiView.Text == "0" &&
                uiModal.Text == "0" &&
                uiOverlay.Text == "0" &&
                uiCurrent.Text == "空闲" &&
                uiStackStatus.Text == "受管理界面 0 · 缓存 0" &&
                uiStackTree.GetRoot() is not null,
                "UI 空状态诊断页没有完整渲染");

            IUiService originalUi = Services.Get<IUiService>();
            ResourceKey uiControlAKey =
                ResourceKey.Create("res://Verification/Automated/Fixtures/UI/UiControlA.tscn");
            ResourceKey uiControlBKey =
                ResourceKey.Create("res://Verification/Automated/Fixtures/UI/UiControlB.tscn");
            Control sceneUi = originalUi.Open(uiControlAKey, UiLayer.Scene);
            Control firstView = originalUi.Open(uiControlAKey, UiLayer.View);
            Control secondView = originalUi.Open(uiControlBKey, UiLayer.View);
            Control modal = originalUi.Open(uiControlAKey, UiLayer.Modal);
            var modalFocus = new Button
            {
                Name = "ModalFocus",
                FocusMode = Control.FocusModeEnum.All
            };
            modal.AddChild(modalFocus);
            modalFocus.GrabFocus();
            Control overlayUi = originalUi.Open(uiControlBKey, UiLayer.Overlay);
            SelectNavigationItem(navigation, uiPage);
            TreeItem? topUiEntry = uiStackTree.GetRoot()?.GetFirstChild();
            Assert(uiScene.Text == "1" &&
                uiView.Text == "2" &&
                uiModal.Text == "1" &&
                uiOverlay.Text == "1" &&
                uiCurrent.Text == "UiControlB" &&
                uiCurrentDetail.Text == uiControlBKey.Value &&
                uiStackStatus.Text == "受管理界面 5 · 缓存 0" &&
                topUiEntry?.GetText(0) == "Overlay" &&
                topUiEntry.GetText(4) == "显示" &&
                topUiEntry.GetNext()?.GetText(0) == "Modal" &&
                topUiEntry.GetNext()?.GetText(4) == "显示 · 焦点" &&
                topUiEntry.GetNext()?.GetTooltipText(4) == "焦点控件：ModalFocus",
                "UI 层数量、当前顶层或栈顺序显示错误");
            originalUi.Close(overlayUi);
            originalUi.Close(modal);
            originalUi.Close(secondView);
            originalUi.Close(firstView);
            originalUi.Close(sceneUi);

            ResourceKey directUiKey =
                ResourceKey.Create(
                    "res://Verification/Automated/Fixtures/UI/UiConfigurableControl.tscn");
            Task<Control> directOpeningUi =
                originalUi.OpenAsync<Control>(
                    directUiKey,
                    UiLayer.Overlay,
                    ConfigureDebuggerUiRequest);
            SelectNavigationItem(navigation, uiPage);
            topUiEntry = uiStackTree.GetRoot()?.GetFirstChild();
            Assert(uiScene.Text == "0" &&
                uiView.Text == "0" &&
                uiModal.Text == "0" &&
                uiOverlay.Text == "0" &&
                uiCurrent.Text == "空闲" &&
                uiStackStatus.Text == "受管理界面 0 · 打开中 1 · 缓存 0" &&
                topUiEntry?.GetText(0) == "Overlay" &&
                topUiEntry.GetText(1) == "—" &&
                topUiEntry.GetText(2) == "Direct" &&
                topUiEntry.GetText(3) == directUiKey.Value &&
                topUiEntry.GetText(4) == "加载中" &&
                topUiEntry.GetText(5) == nameof(DebuggerOverlayRegression) &&
                !string.IsNullOrEmpty(topUiEntry.GetText(6)),
                "ResourceKey 直接异步打开请求没有显示在诊断页");
            Control directUi = await directOpeningUi;
            SelectNavigationItem(navigation, uiPage);
            TreeItem? uiDiagnostic = FindTreeItem(uiStackTree, 0, "诊断");
            Assert(uiDiagnostic?.GetText(1) == "Overlay" &&
                uiDiagnostic.GetText(2) == "Direct" &&
                uiDiagnostic.GetText(3) == directUiKey.Value &&
                uiDiagnostic.GetText(4) == "成功" &&
                uiDiagnostic.GetTooltipText(4).Contains("提交中", StringComparison.Ordinal) &&
                uiDiagnostic.GetTooltipText(4).Contains(" ms", StringComparison.Ordinal),
                "UI 最近异步打开诊断没有显示目标、结果、阶段与耗时");
            originalUi.Close(directUi);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            ResourceKey uiConfigKey =
                ResourceKey.Create("res://Verification/Automated/Fixtures/UI/UiConfigValid.tres");
            UiId reusableUiId = UiId.Create("reusable");
            originalUi.LoadUiConfig(uiConfigKey);
            Task<Control> openingUi = originalUi.OpenAsync<Control>(UiId.Create("configured"));
            SelectNavigationItem(navigation, uiPage);
            topUiEntry = uiStackTree.GetRoot()?.GetFirstChild();
            Assert(uiScene.Text == "0" &&
                uiView.Text == "0" &&
                uiModal.Text == "0" &&
                uiOverlay.Text == "0" &&
                uiCurrent.Text == "空闲" &&
                uiStackStatus.Text == "受管理界面 0 · 打开中 1 · 缓存 0" &&
                topUiEntry?.GetText(0) == "View" &&
                topUiEntry.GetText(1) == "—" &&
                topUiEntry.GetText(2) == "configured" &&
                topUiEntry.GetText(4) == "加载中" &&
                topUiEntry.GetText(5) == "未知" &&
                !string.IsNullOrEmpty(topUiEntry.GetText(6)),
                "UI 异步打开请求没有显示在诊断页");
            Control openedUi = await openingUi;
            originalUi.Close(openedUi);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            Control cachedUi = originalUi.Open(reusableUiId);
            originalUi.Close(cachedUi);
            SelectNavigationItem(navigation, uiPage);
            topUiEntry = uiStackTree.GetRoot()?.GetFirstChild();
            Assert(uiScene.Text == "0" &&
                uiView.Text == "0" &&
                uiModal.Text == "0" &&
                uiOverlay.Text == "0" &&
                uiCurrent.Text == "空闲" &&
                uiStackStatus.Text == "受管理界面 0 · 缓存 1" &&
                topUiEntry?.GetText(0) == "View" &&
                topUiEntry.GetText(1) == "—" &&
                topUiEntry.GetText(2) == "reusable · UiConfigurableControl" &&
                topUiEntry.GetText(4) == "缓存",
                "UI 缓存诊断没有与打开实例正确区分");
            Assert(originalUi.ClearCachedInstance(reusableUiId), "UI 缓存诊断测试清理失败");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            Assert(Services.Unregister(originalUi), "UiService 测试注销失败");
            try
            {
                SelectNavigationItem(navigation, uiPage);
                Assert(uiScene.Text == "未注册" &&
                    uiView.Text == "—" &&
                    uiOverlay.Text == "—" &&
                    uiStackTree.GetRoot() is null,
                    "UiService 未注册状态没有完整降级");

                var unsupportedUi = new UnsupportedUiService();
                Services.Register<IUiService>(unsupportedUi);
                SelectNavigationItem(navigation, uiPage);
                Assert(uiScene.Text == "不支持" &&
                    uiStackStatus.Text == "当前实现不支持 Debug 快照",
                    "UiService 非内置实现没有区分 Debug 快照能力");
                Assert(Services.Unregister<IUiService>(unsupportedUi),
                    "UiService 测试实现注销失败");
            }
            finally
            {
                if (!Services.TryGet<IUiService>(out _))
                    Services.Register(originalUi);
            }

            SelectNavigationItem(navigation, procedurePage);
            Assert(title.Text == "Procedure" &&
                procedureDashboard.Visible &&
                !debuggerLabel.Visible &&
                procedureCurrent.Text == "空闲" &&
                procedureState.Text == "空闲" &&
                procedureResult.Text == "—" &&
                procedureDetails.GetRoot()?.GetChildCount() == 12 &&
                GetDetailValue(procedureDetails, "当前耗时") == "—" &&
                GetDetailValue(procedureDetails, "最近结果") == "—" &&
                GetDetailValue(procedureDetails, "最近耗时") == "—",
                "Procedure 空状态诊断页没有完整渲染");
            IProcedureService procedures = Services.Get<IProcedureService>();
            await procedures.ChangeAsync(new DebuggerProcedure("Debugger.Active"));
            SelectNavigationItem(navigation, procedurePage);
            Assert(procedureCurrent.Text == "Debugger.Active" &&
                procedureResult.Text == "成功" &&
                GetDetailValue(procedureDetails, "最近成功") == "Debugger.Active" &&
                GetDetailValue(procedureDetails, "最近阶段") == "进入" &&
                GetDetailValue(procedureDetails, "最近结果") == "成功" &&
                GetDetailValue(procedureDetails, "最近耗时").EndsWith(" ms", StringComparison.Ordinal),
                "Procedure 成功切换没有更新当前流程和最近结果");
            try
            {
                await procedures.ChangeAsync(
                    new DebuggerProcedure("Debugger.Failed", failEnter: true));
                throw new InvalidOperationException("Procedure 失败用例没有抛出异常");
            }
            catch (ProcedureChangeException)
            {
            }
            SelectNavigationItem(navigation, procedurePage);
            string failureDetail = GetDetailValue(procedureDetails, "最近详情");
            Assert(procedureCurrent.Text == "空闲" &&
                procedureResult.Text == "失败" &&
                GetDetailValue(procedureDetails, "最近阶段") == "进入" &&
                GetDetailValue(procedureDetails, "最近结果") == "失败" &&
                failureDetail.Contains("Debugger.Failed", StringComparison.Ordinal),
                "Procedure 进入失败没有显示最近失败");

            SelectNavigationItem(navigation, executionFlow);
            Assert(title.Text == "运行链路" &&
                procedureDashboard.Visible &&
                !debuggerLabel.Visible &&
                procedureCurrentTitle.Text == "Procedure" &&
                procedureStateTitle.Text == "Scene" &&
                procedurePendingTitle.Text == "UI" &&
                procedureResultTitle.Text == "健康状态" &&
                procedureCurrent.Text == "空闲" &&
                procedureState.Text.Length > 0 &&
                int.TryParse(procedurePending.Text, out _) &&
                procedureResult.Text == "最近失败" &&
                procedureDetails.GetRoot()?.GetChildCount() == 15 &&
                GetDetailValue(procedureDetails, "Procedure 最近结果") == "失败" &&
                GetDetailValue(procedureDetails, "Scene 阶段").Length > 0 &&
                GetDetailValue(procedureDetails, "UI 已打开").Length > 0,
                "运行链路联合诊断页没有聚合 Procedure、Scene 与 UI 状态");
            SelectNavigationItem(navigation, procedurePage);
            Assert(procedureCurrentTitle.Text == "当前流程" &&
                procedureStateTitle.Text == "切换状态" &&
                procedurePendingTitle.Text == "待处理请求" &&
                procedureResultTitle.Text == "失败记录",
                "从运行链路返回 Procedure 后摘要标题没有恢复");

            SelectNavigationItem(navigation, runtime.GetFirstChild());
            bool hasInputActionCount = int.TryParse(inputActions.Text, out int inputActionCount);
            Assert(title.Text == "Input" &&
                !overviewDashboard.Visible &&
                inputDashboard.Visible &&
                !debuggerLabel.Visible &&
                inputBackend.Text.Length > 0 &&
                ulong.TryParse(inputFrame.Text, out _) &&
                hasInputActionCount &&
                inputActionsTree.GetRoot()?.GetChildCount() ==
                    Math.Min(inputActionCount, 32) &&
                inputRouterStatus.Text.Contains("Route r", StringComparison.Ordinal) &&
                inputRouterScopesTree.GetRoot() is not null &&
                inputRouterScopesTree.Columns == 3 &&
                inputContextsTree.Columns == 6 &&
                inputActionsTree.Columns == 8 &&
                inputContextsTree.CustomMinimumSize.Y >= 100f &&
                inputRouterScopesTree.GetColumnTitleAlignment(0) == HorizontalAlignment.Center &&
                inputContextsTree.GetColumnTitleAlignment(0) == HorizontalAlignment.Left &&
                inputActionsTree.GetColumnTitleAlignment(0) == HorizontalAlignment.Left &&
                inputActionsTree.GetColumnTitleAlignment(2) == HorizontalAlignment.Left &&
                inputActionHeader.Text == "Action 状态",
                $"Input 结构化仪表盘没有完整渲染：backend={inputBackend.Text}, " +
                $"frame={inputFrame.Text}, actions={inputActions.Text}, " +
                $"rows={inputActionsTree.GetRoot()?.GetChildCount() ?? -1}");
            Assert(inputContextsTree.GetRoot() is not null,
                "Input Context 列表没有创建根节点");
            if (inputActionCount > 0)
            {
                TreeItem firstInputAction = inputActionsTree.GetRoot()!.GetFirstChild();
                inputActionsSearch.Text = firstInputAction.GetText(0);
                inputActionsSearch.EmitSignal(
                    LineEdit.SignalName.TextChanged,
                    inputActionsSearch.Text);
                Assert(inputActionsTree.GetRoot()?.GetChildCount() >= 1 &&
                    inputActionsMatchStatus.Text.StartsWith("找到 ", StringComparison.Ordinal),
                    "Input Action 搜索没有匹配名称");
            }
            inputActionsSearch.Text = "missing-input-action";
            inputActionsSearch.EmitSignal(
                LineEdit.SignalName.TextChanged,
                inputActionsSearch.Text);
            Assert(inputActionsTree.GetRoot()?.GetChildCount() == 0 &&
                inputActionsMatchStatus.Text == "找到 0 个 Action",
                "Input Action 搜索空结果状态错误");
            inputActionsSearch.Text = string.Empty;
            inputActionsSearch.EmitSignal(
                LineEdit.SignalName.TextChanged,
                inputActionsSearch.Text);

            IInputService originalInput = Services.Get<IInputService>();
            Assert(Services.Unregister(originalInput), "InputService 测试注销失败");
            try
            {
                SelectNavigationItem(navigation, overview);
                Assert(overviewInput.Text == "未注册",
                    "Overview 没有显示 InputService 未注册");
                SelectNavigationItem(navigation, runtime.GetFirstChild());
                Assert(inputBackend.Text == "未注册" &&
                    inputActions.Text == "0" &&
                    inputContextsTree.GetRoot() is null &&
                    inputActionsTree.GetRoot() is null,
                    "InputService 未注册状态没有完整降级");

                var unsupportedInput = new UnsupportedInputService();
                Services.Register<IInputService>(unsupportedInput);
                SelectNavigationItem(navigation, overview);
                Assert(overviewInput.Text == "不支持",
                    "Overview 没有区分 InputService 不支持 Debug 快照");
                SelectNavigationItem(navigation, runtime.GetFirstChild());
                Assert(inputBackend.Text == "不支持" &&
                    inputActionsMatchStatus.Text == "当前实现不支持 Debug 快照",
                    "InputService 已注册但不支持 Debug 快照时状态错误");
                Assert(Services.Unregister<IInputService>(unsupportedInput),
                    "InputService 测试实现注销失败");
            }
            finally
            {
                if (!Services.TryGet<IInputService>(out _))
                    Services.Register(originalInput);
            }
            overlay._Process(0.3d);
            Assert(ulong.TryParse(inputFrame.Text, out _),
                "InputService 恢复后页面没有重新读取快照");

            ISchedulerService originalScheduler = Services.Get<ISchedulerService>();
            ScheduleHandle diagnosticHandle = originalScheduler.Schedule(
                60d,
                static () => { },
                new ScheduleOptions(owner: overlay));
            try
            {
                SelectNavigationItem(navigation, runtime.GetFirstChild().GetNext());
                TreeItem? activeTask = schedulerActiveTasks.GetRoot()?.GetFirstChild();
                Assert(title.Text == "Scheduler", "Scheduler 页面切换失败");
                Assert(schedulerDashboard.Visible && !debuggerLabel.Visible &&
                    int.TryParse(schedulerActive.Text, out _) &&
                    schedulerNext.Text.Length > 0 &&
                    int.TryParse(schedulerProcessDispatch.Text, out _) &&
                    int.TryParse(schedulerPhysicsDispatch.Text, out _) &&
                    int.TryParse(schedulerFailed.Text, out _) &&
                    schedulerActiveTasksStatus.Text.Contains("活动任务", StringComparison.Ordinal) &&
                    activeTask is not null &&
                    activeTask.GetText(1).Contains(overlay.Name.ToString(), StringComparison.Ordinal),
                    "Scheduler 仪表盘没有完整渲染活动任务 Owner 诊断");
            }
            finally
            {
                originalScheduler.Cancel(diagnosticHandle);
            }
            overlay._Process(0.3d);
            TreeItem? recentResult = schedulerRecentResults.GetRoot()?.GetFirstChild();
            Assert(schedulerRecentResultsStatus.Text.Contains("最近结束", StringComparison.Ordinal) &&
                recentResult is not null && recentResult.GetText(2) == "主动取消",
                "Scheduler 仪表盘没有渲染最近结束原因");

            Assert(Services.Unregister(originalScheduler), "SchedulerService 测试注销失败");
            try
            {
                SelectNavigationItem(navigation, overview);
                Assert(overviewScheduler.Text == "未注册",
                    "Overview 没有显示 SchedulerService 未注册");
                SelectNavigationItem(navigation, runtime.GetFirstChild().GetNext());
                Label[] unavailableSchedulerValues =
                {
                    schedulerPaused,
                    schedulerRepeating,
                    schedulerNext,
                    schedulerProcessGame,
                    schedulerProcessUnscaled,
                    schedulerProcessReal,
                    schedulerProcessDispatch,
                    schedulerPhysicsGame,
                    schedulerPhysicsUnscaled,
                    schedulerPhysicsReal,
                    schedulerPhysicsDispatch,
                    schedulerCanceled,
                    schedulerOwnerCanceled,
                    schedulerFailed,
                };
                Assert(schedulerActive.Text == "未注册" &&
                    Array.TrueForAll(unavailableSchedulerValues, label => label.Text == "—") &&
                    schedulerActiveTasksStatus.Text == "—" &&
                    schedulerRecentResultsStatus.Text == "—" &&
                    schedulerActiveTasks.GetRoot() is null &&
                    schedulerRecentResults.GetRoot() is null,
                    "SchedulerService 未注册后仍残留旧指标");

                var unsupportedScheduler = new UnsupportedSchedulerService();
                Services.Register<ISchedulerService>(unsupportedScheduler);
                SelectNavigationItem(navigation, overview);
                Assert(overviewScheduler.Text == "不支持",
                    "Overview 没有区分 SchedulerService 不支持 Debug 快照");
                SelectNavigationItem(navigation, runtime.GetFirstChild().GetNext());
                Assert(schedulerActive.Text == "不支持 Debug 快照" &&
                    Array.TrueForAll(unavailableSchedulerValues, label => label.Text == "—"),
                    "SchedulerService 已注册但不支持 Debug 快照时状态错误");
                Assert(Services.Unregister<ISchedulerService>(unsupportedScheduler),
                    "SchedulerService 测试实现注销失败");
            }
            finally
            {
                if (!Services.TryGet<ISchedulerService>(out _))
                    Services.Register(originalScheduler);
            }
            overlay._Process(0.3d);
            Assert(int.TryParse(schedulerActive.Text, out _),
                "SchedulerService 恢复后页面没有重新读取快照");

            SelectNavigationItem(navigation, runtime.GetFirstChild().GetNext().GetNext());
            Assert(title.Text == "Audio" &&
                audioDashboard.Visible &&
                !debuggerLabel.Visible &&
                audioBgmState.Text.Length > 0 &&
                audioBgmResource.Text.Length > 0 &&
                audioSfx.Text.Contains("/", StringComparison.Ordinal) &&
                audioSfx.Text.Contains("3D", StringComparison.Ordinal) &&
                audioSfxDetail.Text.Contains("已准备", StringComparison.Ordinal) &&
                audioSfxDetail.Text.Contains("等待", StringComparison.Ordinal) &&
                audioSfxDetail.Text.Contains("跟随", StringComparison.Ordinal) &&
                audioSfxDetail.Text.Contains("拒绝", StringComparison.Ordinal) &&
                audioSfxDetail.Text.Contains("抢占", StringComparison.Ordinal) &&
                IsPercentage(audioMasterVolume.Text) &&
                IsPercentage(audioBgmVolume.Text) &&
                IsPercentage(audioSfxVolume.Text),
                "Audio 仪表盘没有完整渲染");

            IAudioService originalAudio = Services.Get<IAudioService>();
            Node runtimeNode = GetNode<Node>("/root/GoDoRuntime");
            bool runtimeWasProcessing = runtimeNode.IsProcessing();
            Task diagnosticBgmRequest;
            runtimeNode.SetProcess(false);
            try
            {
                ResourceKey diagnosticBgmKey = ResourceKey.Create(
                    "res://Verification/Automated/Fixtures/Audio/LoopSilence.tres");
                diagnosticBgmRequest = originalAudio.PlayBgmAsync(diagnosticBgmKey);
                Thread.Sleep(5);
                overlay._Process(0.3d);
                Assert(audioBgmState.Text == "加载中" &&
                    audioBgmStateDetail.Text.Contains("请求", StringComparison.Ordinal) &&
                    audioBgmStateDetail.Text.Contains("ms", StringComparison.Ordinal),
                    "Audio 仪表盘没有显示活动 BGM 请求存活时间");
                originalAudio.StopBgm();
                overlay._Process(0.3d);
                Assert(!audioBgmStateDetail.Text.Contains("请求", StringComparison.Ordinal),
                    "StopBgm 后 Audio 仪表盘仍显示请求存活时间");
            }
            finally
            {
                runtimeNode.SetProcess(runtimeWasProcessing);
            }
            bool diagnosticBgmCanceled = false;
            try
            {
                await diagnosticBgmRequest;
            }
            catch (OperationCanceledException)
            {
                diagnosticBgmCanceled = true;
            }
            Assert(diagnosticBgmCanceled, "Debugger BGM 诊断请求在 Stop 后没有取消");

            Assert(Services.Unregister(originalAudio), "AudioService 测试注销失败");
            try
            {
                SelectNavigationItem(navigation, overview);
                Assert(overviewAudio.Text == "未注册",
                    "Overview 没有显示 AudioService 未注册");
                SelectNavigationItem(
                    navigation,
                    runtime.GetFirstChild().GetNext().GetNext());
                Assert(audioBgmState.Text == "未注册" &&
                    audioBgmResource.Text == "—" &&
                    audioSfx.Text == "—" &&
                    audioMasterVolume.Text == "—" &&
                    audioBgmVolume.Text == "—" &&
                    audioSfxVolume.Text == "—",
                    "AudioService 未注册状态没有完整降级");

                var throwingAudio = new ThrowingAudioService();
                Services.Register<IAudioService>(throwingAudio);
                overlay._Process(0.3d);
                Assert(!audioDashboard.Visible &&
                    debuggerLabel.Visible &&
                    debuggerLabel.Text.Contains("页面读取失败：Audio", StringComparison.Ordinal) &&
                    debuggerLabel.Text.Contains(
                        nameof(ThrowingAudioService),
                        StringComparison.Ordinal),
                    "Audio 页面读取异常没有被隔离并显示");
                Assert(Services.Unregister<IAudioService>(throwingAudio),
                    "AudioService 异常测试实现注销失败");
            }
            finally
            {
                if (!Services.TryGet<IAudioService>(out _))
                    Services.Register(originalAudio);
            }
            overlay._Process(0.3d);
            Assert(audioDashboard.Visible && !debuggerLabel.Visible &&
                IsPercentage(audioMasterVolume.Text),
                "AudioService 恢复后页面没有退出异常降级状态");

            Assert(framework.GetChildCount() == 2, "框架二级页面错误");
            SelectNavigationItem(navigation, framework.GetFirstChild());
            Assert(title.Text == "Services" &&
                servicesDashboard.Visible &&
                !debuggerLabel.Visible &&
                int.TryParse(servicesContracts.Text, out int serviceContractCount) &&
                serviceContractCount > 0 &&
                int.TryParse(servicesImplementations.Text, out int implementationCount) &&
                implementationCount > 0 &&
                servicesTree.GetRoot()?.GetChildCount() == serviceContractCount,
                "Services 结构化快照没有完整渲染");
            TreeItem firstServiceItem = servicesTree.GetRoot()!.GetFirstChild();
            firstServiceItem.Select(0);
            servicesTree.EmitSignal(Tree.SignalName.ItemSelected);
            Assert(servicesSelectionDetail.Text.Contains(" → ", StringComparison.Ordinal) &&
                servicesSelectionDetail.Text.Contains(
                    firstServiceItem.GetText(0),
                    StringComparison.Ordinal),
                "Services 选中项没有显示完整注册关系");
            servicesSearch.Text = firstServiceItem.GetText(1);
            servicesSearch.EmitSignal(LineEdit.SignalName.TextChanged, servicesSearch.Text);
            Assert(servicesTree.GetRoot()?.GetChildCount() >= 1 &&
                servicesMatchStatus.Text.StartsWith("找到 ", StringComparison.Ordinal),
                "Services 搜索没有匹配实现类型");
            servicesSearch.Text = "missing-service-type";
            servicesSearch.EmitSignal(LineEdit.SignalName.TextChanged, servicesSearch.Text);
            Assert(servicesTree.GetRoot()?.GetChildCount() == 0 &&
                servicesMatchStatus.Text.StartsWith("找到 0 / ", StringComparison.Ordinal),
                "Services 搜索空结果状态错误");
            servicesSearch.Text = string.Empty;
            servicesSearch.EmitSignal(LineEdit.SignalName.TextChanged, servicesSearch.Text);
            SelectNavigationItem(navigation, framework.GetFirstChild().GetNext());
            Assert(title.Text == "Events" &&
                eventsDashboard.Visible &&
                !debuggerLabel.Visible &&
                int.TryParse(eventsTypes.Text, out int eventTypeCount) &&
                eventTypeCount > 0 &&
                int.TryParse(eventsListeners.Text, out int eventListenerCount) &&
                eventListenerCount > 0 &&
                eventsTree.GetRoot()?.GetChildCount() == eventTypeCount,
                "Events 结构化快照没有完整渲染");
            TreeItem firstEventItem = eventsTree.GetRoot()!.GetFirstChild();
            firstEventItem.Select(0);
            eventsTree.EmitSignal(Tree.SignalName.ItemSelected);
            Assert(eventsSelectionDetail.Text.Contains(firstEventItem.GetText(0), StringComparison.Ordinal),
                "Events 选中项没有显示完整类型名");
            eventsSearch.Text = firstEventItem.GetText(0);
            eventsSearch.EmitSignal(LineEdit.SignalName.TextChanged, eventsSearch.Text);
            Assert(eventsTree.GetRoot()?.GetChildCount() >= 1 &&
                eventsMatchStatus.Text.StartsWith("找到 ", StringComparison.Ordinal),
                "Events 搜索没有匹配事件类型");
            eventsSearch.Text = "missing-event-type";
            eventsSearch.EmitSignal(LineEdit.SignalName.TextChanged, eventsSearch.Text);
            Assert(eventsTree.GetRoot()?.GetChildCount() == 0 &&
                eventsMatchStatus.Text.StartsWith("找到 0 / ", StringComparison.Ordinal),
                "Events 搜索空结果状态错误");
            eventsSearch.Text = string.Empty;
            eventsSearch.EmitSignal(LineEdit.SignalName.TextChanged, eventsSearch.Text);

            EventChannel.On<DebuggerEventSourceEvent>(OnDebuggerEventSource, priority: -5);
            bool sourceRegistered = true;
            try
            {
                eventsSearch.EmitSignal(LineEdit.SignalName.TextChanged, eventsSearch.Text);
                TreeItem? sourceEventItem =
                    FindTreeItem(eventsTree, 0, nameof(DebuggerEventSourceEvent));
                Assert(sourceEventItem is not null, "Events 未显示监听来源回归事件");
                sourceEventItem!.Select(0);
                eventsTree.EmitSignal(Tree.SignalName.ItemSelected);
                TreeItem? sourceItem = eventsListenerSources.GetRoot()?.GetFirstChild();
                Assert(eventsListenerSourcesStatus.Text == "监听来源 1 / 上限 64" &&
                    sourceItem is not null &&
                    sourceItem.GetText(0).Contains(nameof(OnDebuggerEventSource), StringComparison.Ordinal) &&
                    sourceItem.GetText(1) == "On" &&
                    sourceItem.GetText(2).Contains(nameof(DebuggerOverlayRegression), StringComparison.Ordinal) &&
                    sourceItem.GetText(3) == "-5" &&
                    !string.IsNullOrEmpty(sourceItem.GetText(4)),
                    "Events 监听来源详情渲染错误");

                EventChannel.Off<DebuggerEventSourceEvent>(OnDebuggerEventSource);
                sourceRegistered = false;
                eventsTree.EmitSignal(Tree.SignalName.ItemSelected);
                Assert(eventsListenerSourcesStatus.Text == "监听来源 0 / 上限 64" &&
                    eventsListenerSources.GetRoot()?.GetChildCount() == 0,
                    "Events 监听来源没有在 Off 后立即移除");
            }
            finally
            {
                if (sourceRegistered)
                    EventChannel.Off<DebuggerEventSourceEvent>(OnDebuggerEventSource);
            }

            VerifyEventCapture(
                overlay, toggle, navigation, framework.GetFirstChild(), framework.GetFirstChild().GetNext(),
                eventsDashboard, eventsTree);

            Assert(console.GetChildCount() == 0, "控制台仍保留旧的单选过滤子页面");
            SelectNavigationItem(navigation, console);
            search.Text = "missing-empty-console-query";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            Assert(debuggerLabel.Text.Length == 0 &&
                pageStatus.Text == "日志 0" &&
                fileLink.Text.StartsWith("godo_framework.log (", StringComparison.Ordinal) &&
                fileLink.TooltipText.Contains("godo_framework.log", StringComparison.Ordinal) &&
                warningFilter.Text == "Warning (0)" &&
                errorFilter.Text == "Error (0)",
                "控制台空筛选结果状态或 ErrorHub 初始计数错误");
            search.Text = string.Empty;
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);

            ErrorHub.Warn("Debugger warning filter", "DebuggerRegression");
            LogHub.Info("Debugger chronological bridge", "DebuggerRegression");
            ErrorHub.Report(
                new InvalidOperationException(
                    "Debugger error filter",
                    new ArgumentException("Debugger root cause")),
                "DebuggerRegression",
                context: "phase=console");
            overlay._Process(0.3d);
            Assert(warningFilter.Text == "Warning (1)" &&
                errorFilter.Text == "Error (1)" &&
                toggle.Text.StartsWith("FPS: ", StringComparison.Ordinal) &&
                !toggle.Text.Contains('W') &&
                !toggle.Text.Contains('E') &&
                toggle.GetThemeColor("font_color") == new Color(1f, 0.42f, 0.38f) &&
                toggle.GetThemeColor("font_outline_color") == new Color(1f, 0.42f, 0.38f) &&
                debuggerLabel.BbcodeEnabled &&
                debuggerLabel.Text.Contains("[color=#e4b85a]", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("[color=#ff7770]", StringComparison.Ordinal) &&
                debuggerLabel.GetParsedText().Contains(
                    "Debugger warning filter",
                    StringComparison.Ordinal) &&
                debuggerLabel.GetParsedText().Contains(
                    "Debugger error filter",
                    StringComparison.Ordinal) &&
                debuggerLabel.GetParsedText().Contains(
                    "(phase=console)",
                    StringComparison.Ordinal) &&
                debuggerLabel.GetParsedText().Contains(
                    "Cause: ArgumentException: Debugger root cause",
                    StringComparison.Ordinal),
                "ErrorHub Warning/Error 摘要或 FPS 紧凑文本错误");
            string chronologicalConsole = debuggerLabel.GetParsedText();
            Assert(
                !chronologicalConsole.Contains("最近警告 / 错误", StringComparison.Ordinal) &&
                chronologicalConsole.IndexOf(
                    "Debugger warning filter",
                    StringComparison.Ordinal) <
                chronologicalConsole.IndexOf(
                    "Debugger chronological bridge",
                    StringComparison.Ordinal) &&
                chronologicalConsole.IndexOf(
                    "Debugger chronological bridge",
                    StringComparison.Ordinal) <
                chronologicalConsole.IndexOf(
                    "Debugger error filter",
                    StringComparison.Ordinal),
                "控制台没有按时间混排普通日志与 Warning/Error");
            Assert(
                fileLink.CustomMinimumSize.Y == olderPage.CustomMinimumSize.Y &&
                fileLink.CustomMinimumSize.Y == newerPage.CustomMinimumSize.Y,
                "控制台文件按钮与翻页按钮高度没有对齐");
            warningFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(warningFilter.ButtonPressed && !allFilter.ButtonPressed &&
                debuggerLabel.Text.Contains("Debugger warning filter", StringComparison.Ordinal) &&
                !debuggerLabel.Text.Contains("Debugger error filter", StringComparison.Ordinal),
                "控制台 Warning 独占筛选失败");
            errorFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(warningFilter.ButtonPressed && errorFilter.ButtonPressed &&
                debuggerLabel.Text.Contains("Debugger warning filter", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("Debugger error filter", StringComparison.Ordinal),
                "控制台 Warning + Error 组合筛选失败");
            warningFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(!warningFilter.ButtonPressed && errorFilter.ButtonPressed &&
                !debuggerLabel.Text.Contains("Debugger warning filter", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("Debugger error filter", StringComparison.Ordinal),
                "控制台取消 Warning 筛选失败");
            errorFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(allFilter.ButtonPressed && !errorFilter.ButtonPressed,
                "控制台取消最后一个 Error 筛选后没有恢复 All");

            search.Text = "Debugger root cause";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            Assert(debuggerLabel.GetParsedText().Contains(
                    "Debugger error filter",
                    StringComparison.Ordinal),
                "控制台搜索无法匹配错误根因");
            search.Text = string.Empty;
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);

            for (int index = 0; index < LogHub.DebugHistoryCapacity - 18; index++)
            {
                LogHub.AddDebugHistoryEntryForTesting(
                    $"prefill-entry-{index}",
                    "DebuggerRegression");
            }
            LogHub.Debug("Debugger debug filter", "DebuggerRegression");
            LogHub.Info("Debugger search needle", "DebuggerRegression");
            for (int index = 0; index < 8; index++)
            {
                LogHub.Debug($"Debugger debug sample {index}", "DebuggerRegression");
                LogHub.Info($"Debugger info sample {index}", "DebuggerRegression");
            }
            Stopwatch firstConsoleRender = Stopwatch.StartNew();
            SelectNavigationItem(navigation, console);
            firstConsoleRender.Stop();
            Assert(firstConsoleRender.Elapsed < TimeSpan.FromMilliseconds(500),
                $"控制台首次渲染 1000 条历史耗时过长：{firstConsoleRender.Elapsed.TotalMilliseconds:0.0} ms");
            for (int frame = 0; frame < 3; frame++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(title.Text == "控制台", "控制台页面标题错误");
            Assert(consoleToolbar.Visible && consoleFilters.Visible && consolePagination.Visible,
                "控制台工具栏、筛选栏或分页栏没有显示");
            Assert(allFilter.ButtonPressed &&
                allFilter.Text.StartsWith("All (", StringComparison.Ordinal) &&
                allFilter.Text.EndsWith(')') &&
                debugFilter.Text.StartsWith("Debug (", StringComparison.Ordinal) &&
                debugFilter.Text.EndsWith(')') &&
                infoFilter.Text.StartsWith("Info (", StringComparison.Ordinal) &&
                infoFilter.Text.EndsWith(')') &&
                debuggerLabel.Text.Contains("Debugger debug sample 7", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("Debugger info sample 7", StringComparison.Ordinal) &&
                !debuggerLabel.Text.Contains("【最近日志】", StringComparison.Ordinal) &&
                olderPage.Text == "上一页" &&
                newerPage.Text == "下一页" &&
                latestPage.Text == "最新日志",
                "控制台默认 All 状态或计数标签错误");

            debugFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(debugFilter.ButtonPressed && !allFilter.ButtonPressed &&
                debuggerLabel.Text.Contains("Debugger debug filter", StringComparison.Ordinal) &&
                !debuggerLabel.Text.Contains("Debugger search needle", StringComparison.Ordinal),
                "控制台从 All 切换到单独 Debug 失败");
            infoFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(debugFilter.ButtonPressed && infoFilter.ButtonPressed &&
                debuggerLabel.Text.Contains("Debugger debug filter", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("Debugger search needle", StringComparison.Ordinal),
                "控制台 Debug + Info 多选失败");
            debugFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(!debugFilter.ButtonPressed && infoFilter.ButtonPressed &&
                !debuggerLabel.Text.Contains("Debugger debug filter", StringComparison.Ordinal) &&
                debuggerLabel.Text.Contains("Debugger search needle", StringComparison.Ordinal),
                "控制台取消 Debug 筛选失败");
            infoFilter.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(allFilter.ButtonPressed && !infoFilter.ButtonPressed,
                "控制台取消最后一个等级后没有恢复 All");

            int unchangedRenderCount = overlay.ConsoleRenderCount;
            overlay._Process(0.3d);
            Assert(overlay.ConsoleRenderCount == unchangedRenderCount,
                "控制台内容未变化时仍重复构建日志文本");

            search.Text = "needle";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            Assert(debuggerLabel.Text.Contains("Debugger search needle", StringComparison.Ordinal),
                "控制台搜索没有保留匹配日志");
            search.Text = "missing-query";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            Assert(!debuggerLabel.Text.Contains("Debugger search needle", StringComparison.Ordinal),
                "控制台搜索没有过滤不匹配日志");

            search.Text = string.Empty;
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            pause.EmitSignal(BaseButton.SignalName.Pressed);
            string pausedText = debuggerLabel.Text;
            int pausedScrollCount = overlay.ConsoleScrollToBottomCount;
            LogHub.Info("Debugger paused refresh", "DebuggerRegression");
            overlay._Process(0.3d);
            Assert(pause.Text == "继续" &&
                debuggerLabel.Text == pausedText &&
                overlay.ConsoleScrollToBottomCount == pausedScrollCount,
                "控制台暂停后仍自动刷新");
            pause.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(pause.Text == "暂停" &&
                debuggerLabel.Text.Contains("Debugger paused refresh", StringComparison.Ordinal),
                "控制台继续后没有刷新");

            int stressRenderCount = overlay.ConsoleRenderCount;
            for (int index = 0; index < LogHub.DebugHistoryCapacity; index++)
            {
                LogHub.AddDebugHistoryEntryForTesting(
                    $"history-entry-{index}",
                    "DebuggerRegression");
            }
            overlay._Process(0.3d);
            Assert(overlay.ConsoleRenderCount == stressRenderCount + 1 &&
                debuggerLabel.Text.Contains("history-entry-999", StringComparison.Ordinal) &&
                !debuggerLabel.Text.Contains("history-entry-0", StringComparison.Ordinal),
                "控制台高日志量最新页或有界历史显示错误");
            Assert(pageStatus.Text.StartsWith("日志 10", StringComparison.Ordinal) &&
                pageStatus.Text.EndsWith("11/11", StringComparison.Ordinal) &&
                !olderPage.Disabled && newerPage.Disabled && latestPage.Disabled,
                "控制台混排 Warning/Error 后的最新分页状态错误");

            search.Text = "history-entry-0";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            Assert(debuggerLabel.Text.Contains("history-entry-0", StringComparison.Ordinal) &&
                pageStatus.Text.Contains("日志 1", StringComparison.Ordinal),
                "控制台未能从完整 1000 条历史中搜索最早日志");

            search.Text = "history-entry";
            search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
            for (int index = 0; index < 9; index++)
                olderPage.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(debuggerLabel.Text.Contains("history-entry-0", StringComparison.Ordinal) &&
                pageStatus.Text.Contains("1–100", StringComparison.Ordinal) &&
                olderPage.Disabled && !newerPage.Disabled && !latestPage.Disabled,
                "控制台无法翻到最早一页日志");
            int latestScrollCount = overlay.ConsoleScrollToBottomCount;
            latestPage.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(debuggerLabel.Text.Contains("history-entry-999", StringComparison.Ordinal) &&
                pageStatus.Text.Contains("901–1000", StringComparison.Ordinal) &&
                newerPage.Disabled && latestPage.Disabled &&
                overlay.ConsoleScrollToBottomCount == latestScrollCount + 1,
                "控制台最新日志按钮没有返回最后一页");
            latestScrollCount = overlay.ConsoleScrollToBottomCount;
            latestPage.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(overlay.ConsoleScrollToBottomCount == latestScrollCount + 1,
                "控制台已在最新页时最新日志按钮没有重新滚到底部");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            int scrollEvaluationCount = overlay.ConsoleScrollEvaluationCount;
            consoleScrollBar.Value = consoleScrollBar.MinValue;
            for (int index = 0; index < 64; index++)
            {
                consoleScrollBar.EmitSignal(
                    Godot.Range.SignalName.ValueChanged,
                    consoleScrollBar.Value);
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(!latestPage.Disabled &&
                overlay.ConsoleScrollEvaluationCount == scrollEvaluationCount + 1,
                "控制台滚动信号风暴没有合并为一次离底状态检查");
            consoleScrollBar.Value = consoleScrollBar.MaxValue;
            consoleScrollBar.EmitSignal(Godot.Range.SignalName.ValueChanged, consoleScrollBar.Value);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(latestPage.Disabled,
                "控制台手动滚到底部后没有恢复最新日志跟随");
            consoleScrollBar.Value = consoleScrollBar.MinValue;
            consoleScrollBar.EmitSignal(Godot.Range.SignalName.ValueChanged, consoleScrollBar.Value);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(!latestPage.Disabled,
                "控制台再次滚离底部后最新日志按钮没有启用");
            latestScrollCount = overlay.ConsoleScrollToBottomCount;
            LogHub.Debug("Debugger follow suspended", "DebuggerRegression");
            overlay._Process(0.3d);
            Assert(overlay.ConsoleScrollToBottomCount == latestScrollCount,
                "控制台滚动离开底部后仍自动跟随最新日志");
            latestPage.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(latestPage.Disabled &&
                overlay.ConsoleScrollToBottomCount == latestScrollCount + 1,
                "控制台手动返回最新日志后没有恢复自动跟随");
            copy.EmitSignal(BaseButton.SignalName.Pressed);

            panel.Position = new Vector2(80f, 64f);
            panel.Size = new Vector2(520f, 340f);
            reset.EmitSignal(BaseButton.SignalName.Pressed);
            Assert(panel.Position == new Vector2(12f, 12f) &&
                panel.Size.X >= 480f &&
                panel.Size.Y >= 300f,
                "Debugger 默认布局没有恢复");

            EmitMouseTap(toggle);
            Assert(!body.Visible && !title.Visible && !reset.Visible && !resizeRow.Visible,
                "Debugger 点击后未折叠");
            Assert(toggle.SizeFlagsHorizontal == Control.SizeFlags.ShrinkBegin &&
                panel.Size == panel.GetCombinedMinimumSize(),
                "Debugger 再次折叠后入口内背景宽度错误");

            Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
            EmitScreenTouch(toggle, index: 0, pressed: true);
            EmitScreenDrag(toggle, index: 0, viewportSize);
            EmitScreenTouch(toggle, index: 0, pressed: false);
            Vector2 collapsedEdgePosition = panel.Position;
            Assert(!body.Visible &&
                Mathf.IsEqualApprox(
                    collapsedEdgePosition.X,
                    viewportSize.X - panel.Size.X - 12f) &&
                Mathf.IsEqualApprox(
                    collapsedEdgePosition.Y,
                    viewportSize.Y - panel.Size.Y - 12f),
                "Debugger 折叠入口没有完整限制在视口内，或触摸拖动错误展开");

            EmitScreenTap(toggle, index: 1);
            Vector2 edgeExpandedPosition = panel.Position;
            Vector2 edgeExpandedSize = panel.Size;
            Assert(body.Visible &&
                Mathf.IsEqualApprox(edgeExpandedSize.X, Mathf.Min(720f, viewportSize.X - 24f)) &&
                Mathf.IsEqualApprox(edgeExpandedSize.Y, Mathf.Min(440f, viewportSize.Y - 24f)) &&
                edgeExpandedPosition.X >= 12f &&
                edgeExpandedPosition.Y >= 12f &&
                edgeExpandedPosition.X + edgeExpandedSize.X <= viewportSize.X - 12f + 0.5f &&
                edgeExpandedPosition.Y + edgeExpandedSize.Y <= viewportSize.Y - 12f + 0.5f,
                "Debugger 靠近视口边缘展开时没有优先保留尺寸并自动避让");

            EmitScreenTouch(header, index: 2, pressed: true);
            EmitScreenDrag(header, index: 2, new Vector2(-32f, -24f));
            EmitScreenTouch(header, index: 2, pressed: false);
            Vector2 movedExpandedPosition = panel.Position;
            Assert(body.Visible && movedExpandedPosition != edgeExpandedPosition,
                "Debugger 展开标题栏未响应触摸拖动");

            EmitScreenTap(toggle, index: 3);
            Assert(!body.Visible && panel.Position == collapsedEdgePosition,
                "Debugger 折叠后没有恢复入口位置");
            EmitMouseTap(toggle);
            Assert(body.Visible && panel.Position == movedExpandedPosition,
                "Debugger 再次展开后没有恢复面板位置");

            Vector2I originalWindowSize = GetWindow().Size;
            GetWindow().Size = new Vector2I(560, 360);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            overlay._Process(0.3d);
            Vector2 reducedViewportSize = GetViewport().GetVisibleRect().Size;
            Assert(panel.Position.X >= 12f &&
                panel.Position.Y >= 12f &&
                panel.Position.X + panel.Size.X <= reducedViewportSize.X - 12f + 0.5f &&
                panel.Position.Y + panel.Size.Y <= reducedViewportSize.Y - 12f + 0.5f,
                "Debugger 在视口缩小时没有保持在安全边距内");
            GetWindow().Size = originalWindowSize;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            overlay._Process(0.3d);
            Assert(Mathf.IsEqualApprox(panel.Size.X, 720f) &&
                Mathf.IsEqualApprox(panel.Size.Y, 440f),
                "Debugger 视口恢复后没有恢复首选展开尺寸");

            reset.EmitSignal(BaseButton.SignalName.Pressed);
            EmitMouseTap(toggle);
            Assert(!body.Visible && panel.Position == new Vector2(12f, 12f),
                "Debugger 最终折叠或重置位置错误");

            GD.Print("[DebuggerOverlayRegression] PASS: Debug 节点与快照页面");
#else
            Assert(GetNodeOrNull<Node>("/root/GoDoRuntime/GoDoDebugger") is null,
                "Release 构建仍创建了 Debugger 节点");
            GD.Print("[DebuggerOverlayRegression] PASS: Release 未创建 Debugger");
#endif
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"[DebuggerOverlayRegression] FAIL: {exception}");
            GetTree().Quit(1);
        }
    }

#if DEBUG
    private static void VerifyEventCapture(
        DebuggerOverlay overlay, Button toggle, Tree navigation, TreeItem services, TreeItem events,
        VBoxContainer dashboard, Tree tree)
    {
        Button capture = dashboard.GetNode<Button>("Capture/Toggle");
        Label status = dashboard.GetNode<Label>("Capture/Status");
        Assert(status.Text == "未采集" && tree.Columns == 2 && capture.FocusMode == Control.FocusModeEnum.None,
            "Events 在手动开启前显示采集数据，或采集按钮会抢焦点");
        capture.EmitSignal(BaseButton.SignalName.Pressed);
        EventChannel.Emit<DebuggerCaptureEvent>();
        overlay._Process(0.3d);
        TreeItem? row = FindTreeItem(tree, 0, nameof(DebuggerCaptureEvent));
        Assert(capture.Text == "停止采集" && status.Text.StartsWith("采集中", StringComparison.Ordinal) &&
            row is not null && row.GetText(1) == "0" && row.GetText(2) == "1 / 1 / 0 / 0",
            "Events 未显示从未订阅的事件和计数");
        EventChannel.Emit<DebuggerCaptureEvent>();
        overlay._Process(0.3d);
        Assert(ReferenceEquals(row, FindTreeItem(tree, 0, nameof(DebuggerCaptureEvent))) &&
            row!.GetText(2) == "2 / 2 / 0 / 0", "采集更新重建了表行或遗漏了新的计数");

        SelectNavigationItem(navigation, services);
        EventChannel.Emit<DebuggerCaptureEvent>();
        SelectNavigationItem(navigation, events);
        AssertStopped("2 / 2 / 0 / 0");

        capture.EmitSignal(BaseButton.SignalName.Pressed);
        EventChannel.Emit<DebuggerCaptureEvent>();
        EmitMouseTap(toggle);
        EventChannel.Emit<DebuggerCaptureEvent>();
        EmitMouseTap(toggle);
        AssertStopped("1 / 1 / 0 / 0");

        capture.EmitSignal(BaseButton.SignalName.Pressed);
        EventChannel.Emit<DebuggerCaptureEvent>();
        capture.EmitSignal(BaseButton.SignalName.Pressed);
        EventChannel.Emit<DebuggerCaptureEvent>();
        overlay._Process(0.3d);
        AssertStopped("1 / 1 / 0 / 0");

        void AssertStopped(string expected)
        {
            Assert(capture.Text == "开始采集" && status.Text.StartsWith("已停止", StringComparison.Ordinal) &&
                FindTreeItem(tree, 0, nameof(DebuggerCaptureEvent))?.GetText(2) == expected,
                "停止后 Events 没有保留计数，或仍在采集");
        }
    }

    private readonly struct DebuggerCaptureEvent : IEventMessage;

    private static void EmitMouseTap(Control control)
    {
        EmitMouseButton(control, pressed: true);
        EmitMouseButton(control, pressed: false);
    }

    private static void EmitMouseButton(Control control, bool pressed)
    {
        control.EmitSignal(
            Control.SignalName.GuiInput,
            new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left,
                Pressed = pressed,
            });
    }

    private static void EmitMouseMotion(Control control, Vector2 relative)
    {
        control.EmitSignal(
            Control.SignalName.GuiInput,
            new InputEventMouseMotion { Relative = relative });
    }

    private static void EmitScreenTap(Control control, int index)
    {
        EmitScreenTouch(control, index, pressed: true);
        EmitScreenTouch(control, index, pressed: false);
    }

    private static void EmitScreenTouch(Control control, int index, bool pressed)
    {
        control.EmitSignal(
            Control.SignalName.GuiInput,
            new InputEventScreenTouch
            {
                Index = index,
                Pressed = pressed,
            });
    }

    private static void EmitScreenDrag(Control control, int index, Vector2 relative)
    {
        control.EmitSignal(
            Control.SignalName.GuiInput,
            new InputEventScreenDrag
            {
                Index = index,
                Relative = relative,
            });
    }

    private static void SelectNavigationItem(Tree navigation, TreeItem item)
    {
        item.Select(0);
        navigation.EmitSignal(Tree.SignalName.ItemSelected);
    }

    private static bool IsPercentage(string text)
    {
        return text.EndsWith('%') &&
            int.TryParse(text.AsSpan(0, text.Length - 1), out int value) &&
            value >= 0 &&
            value <= 100;
    }

    private sealed class UnsupportedInputService : IInputService
    {
        public bool IsReady => false;
        public InputFrame Frame => default;
        public InputDeviceKind ActiveDevice => InputDeviceKind.Unknown;
        public InputBackendCapabilities Capabilities => InputBackendCapabilities.None;

        public bool TryGetRebinding(out IInputRebinding? rebinding)
        {
            rebinding = null;
            return false;
        }

        public bool TryGetRebindingPersistence(out IInputRebindingPersistence? persistence)
        {
            persistence = null;
            return false;
        }

        public bool TryGetPromptQuery(out IInputPromptQuery? promptQuery)
        {
            promptQuery = null;
            return false;
        }

        public void SetBaseContext(InputContextId context)
        {
        }

        public void PushContext(
            InputContextId context,
            InputContextMode mode = InputContextMode.Exclusive)
        {
        }

        public InputContextLease PushContextScoped(
            InputContextId context,
            InputContextMode mode = InputContextMode.Exclusive) =>
            throw new NotSupportedException();

        public void PopContext(InputContextId expectedContext)
        {
        }

        public bool IsContextActive(InputContextId context) => false;
    }

    private sealed class UnsupportedSchedulerService : ISchedulerService
    {
        public ScheduleHandle Schedule(
            double delaySeconds,
            Action callback,
            ScheduleOptions options = default) => default;

        public ScheduleHandle ScheduleRepeating(
            double intervalSeconds,
            Action callback,
            ScheduleOptions options = default) => default;

        public ScheduleHandle ScheduleRepeating(
            double initialDelaySeconds,
            double intervalSeconds,
            Action callback,
            ScheduleOptions options = default) => default;

        public Task DelayAsync(
            double delaySeconds,
            ScheduleOptions options = default,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public bool Cancel(ScheduleHandle handle) => false;
        public bool Pause(ScheduleHandle handle) => false;
        public bool Resume(ScheduleHandle handle) => false;
        public bool IsScheduled(ScheduleHandle handle) => false;

        public bool TryGetRemainingSeconds(
            ScheduleHandle handle,
            out double remainingSeconds)
        {
            remainingSeconds = 0d;
            return false;
        }
    }

    private sealed class UnsupportedDataTableService : IDataTableService
    {
        public Task LoadAsync(
            DataTableSetDefinition definition,
            string runtimeDirectory,
            Action<DataTableLoadProgress>? progress = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public bool IsLoaded(string dataSetId) => false;

        public TTable GetTable<TTable>(string dataSetId, string tableId)
            where TTable : class =>
            throw new InvalidOperationException(nameof(UnsupportedDataTableService));

        public bool Unload(string dataSetId) => false;
    }

    private sealed class UnsupportedUiService : IUiService
    {
        public void LoadUiConfig(ResourceKey key) =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public Control Open(UiId id) =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public TView Open<TView>(UiId id, Action<TView>? configure = null)
            where TView : Control =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public Task<TView> OpenAsync<TView>(
            UiId id,
            Action<TView>? configure = null,
            Action<float>? onProgress = null,
            CancellationToken cancellationToken = default)
            where TView : Control =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public Control Open(ResourceKey key, UiLayer layer) =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public TView Open<TView>(ResourceKey key, UiLayer layer, Action<TView>? configure = null)
            where TView : Control =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public Task<TView> OpenAsync<TView>(
            ResourceKey key,
            UiLayer layer,
            Action<TView>? configure = null,
            Action<float>? onProgress = null,
            CancellationToken cancellationToken = default)
            where TView : Control =>
            throw new InvalidOperationException(nameof(UnsupportedUiService));

        public bool IsOpen(UiId id) => false;

        public int GetOpenCount(UiId id) => 0;

        public bool IsOpening(UiId id) => false;

        public int GetOpeningCount(UiId id) => 0;

        public int CancelOpenRequests(UiId id) => 0;

        public int CancelOpenRequests(UiLayer layer) => 0;

        public bool HasCachedInstance(UiId id) => false;

        public bool ClearCachedInstance(UiId id) => false;

        public int ClearCachedInstances() => 0;

        public bool TryGetTop(UiId id, out Control? view)
        {
            view = null;
            return false;
        }

        public bool TryGetTop<TView>(UiId id, out TView? view)
            where TView : Control
        {
            view = null;
            return false;
        }

        public bool TryGetTop(UiLayer layer, out Control? view)
        {
            view = null;
            return false;
        }

        public void Close(Control view)
        {
        }

        public bool TryClose(Control view) => false;

        public bool TryClose(UiId id) => false;

        public int CloseAll(UiId id) => 0;

        public int CloseAll(UiLayer layer) => 0;

        public int CloseTo(Control view) => 0;

        public int CloseTo(UiId id) => 0;

        public bool TryGoBack() => false;
    }

    private sealed class DebuggerProcedure : IProcedure
    {
        private readonly bool _failEnter;

        public string Name { get; }

        public DebuggerProcedure(string name, bool failEnter = false)
        {
            Name = name;
            _failEnter = failEnter;
        }

        public Task EnterAsync(ProcedureContext context) =>
            _failEnter
                ? Task.FromException(new InvalidOperationException("Debugger Procedure 进入失败"))
                : Task.CompletedTask;

        public Task ExitAsync(ProcedureContext context) => Task.CompletedTask;
    }

    private sealed class ThrowingAudioService : IAudioService
    {
        public ResourceKey? CurrentBgm =>
            throw new InvalidOperationException(nameof(ThrowingAudioService));
        public bool IsBgmPlaying => false;
        public bool IsBgmLoading => false;
        public BgmPlaybackState BgmState => BgmPlaybackState.Stopped;
        public int ActiveSfxCount => 0;
        public int PendingSfxCount => 0;
        public int PreparedSfxVoiceCount => 0;
        public int MaxSfxVoices => 0;
        public long RejectedSfxCount => 0;
        public long PreemptedSfxCount => 0;
        public int ActiveSfx3DCount => 0;
        public int PendingSfx3DCount => 0;
        public int PreparedSfx3DVoiceCount => 0;
        public int MaxSfx3DVoices => 0;
        public int FollowingSfx3DCount => 0;
        public int MaxFollowingSfx3DVoices => 0;
        public long RejectedSfx3DCount => 0;
        public long PreemptedSfx3DCount => 0;

        public Task PlayBgmAsync(ResourceKey key, bool restart = false) =>
            Task.CompletedTask;

        public Task CrossfadeBgmAsync(
            ResourceKey key,
            double durationSeconds,
            System.Threading.CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task FadeOutBgmAsync(
            double durationSeconds,
            System.Threading.CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void PauseBgm()
        {
        }

        public void ResumeBgm()
        {
        }

        public void StopBgm()
        {
        }

        public Task<bool> PlaySfxAsync(ResourceKey key) =>
            Task.FromResult(false);

        public Task<bool> PlaySfxAsync(
            ResourceKey key,
            float volumeLinear,
            float pitchScale = 1f) =>
            Task.FromResult(false);

        public Task<SfxPlaybackResult> PlaySfxAsync(
            ResourceKey key,
            SfxPlaybackOptions options) =>
            Task.FromResult(new SfxPlaybackResult());

        public Task PrepareSfxAsync(
            ResourceKey key,
            System.Threading.CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public int PrewarmSfxVoices(int targetVoiceCount) => 0;

        public Task<Sfx3DPlaybackResult> PlaySfx3DAsync(
            ResourceKey key,
            Vector3 globalPosition,
            Sfx3DPlaybackOptions options) =>
            Task.FromResult(new Sfx3DPlaybackResult());

        public Task<Sfx3DPlaybackResult> PlaySfx3DFollowAsync(
            ResourceKey key,
            Node3D target,
            Vector3 localOffset,
            Sfx3DPlaybackOptions options) =>
            Task.FromResult(new Sfx3DPlaybackResult());

        public int PrewarmSfx3DVoices(int targetVoiceCount) => 0;

        public bool IsSfx3DPlaying(Sfx3DPlaybackHandle handle) => false;

        public bool TryStopSfx3D(Sfx3DPlaybackHandle handle) => false;

        public void StopAllSfx3D()
        {
        }

        public bool IsSfxPlaying(SfxPlaybackHandle handle) => false;

        public bool TryStopSfx(SfxPlaybackHandle handle) => false;

        public void StopAllSfx()
        {
        }

        public float GetVolume(AudioGroup group) => 0f;

        public void SetVolume(AudioGroup group, float linearVolume)
        {
        }
    }
#endif

#if DEBUG
    private void ConfigureDebuggerUiRequest(Control view)
    {
    }

    private readonly struct DebuggerEventSourceEvent : IEventMessage
    {
    }

    private void OnDebuggerEventSource(DebuggerEventSourceEvent message)
    {
    }
#endif

    private static string GetDetailValue(Tree tree, string name)
    {
        TreeItem? item = tree.GetRoot()?.GetFirstChild();
        while (item is not null)
        {
            if (item.GetText(0) == name)
                return item.GetText(1);

            item = item.GetNext();
        }

        return string.Empty;
    }

    private static TreeItem? FindTreeItem(Tree tree, int column, string value)
    {
        TreeItem? item = tree.GetRoot()?.GetFirstChild();
        while (item is not null)
        {
            if (item.GetText(column) == value)
                return item;

            item = item.GetNext();
        }

        return null;
    }

    private static TreeItem? FindTreeItemContaining(Tree tree, int column, string value)
    {
        TreeItem? item = tree.GetRoot()?.GetFirstChild();
        while (item is not null)
        {
            if (item.GetText(column).Contains(value, StringComparison.Ordinal))
                return item;

            item = item.GetNext();
        }

        return null;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
