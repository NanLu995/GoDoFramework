#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Godot;

#nullable enable

namespace GoDo;

public sealed partial class DebuggerOverlay : CanvasLayer
{
    private sealed class FrameworkPanels
    {
        private readonly DebuggerOverlay _overlay;
        private readonly Control _servicesDashboard;
        private LineEdit? _servicesSearch;
        private Label? _servicesContractsValue;
        private Label? _servicesImplementationsValue;
        private Label? _servicesMatchStatus;
        private Tree? _servicesTree;
        private Label? _servicesSelectionDetail;
        private readonly Control _eventsDashboard;
        private LineEdit? _eventsSearch;
        private Label? _eventsTypesValue;
        private Label? _eventsListenersValue;
        private Label? _eventsMatchStatus;
        private Tree? _eventsTree;
        private Button? _eventCaptureToggle;
        private Label? _eventCaptureStatus;
        private EventChannel.EventDebugCapture? _eventCapture;
        private readonly Dictionary<Type, TreeItem> _eventCaptureRows = new();
        private long _renderedCapturePublications;
        private Label? _eventsSelectionDetail;
        private Label? _eventsListenerSourcesStatus;
        private Tree? _eventsListenerSourcesTree;
        private string _selectedEventTypeName = string.Empty;
        private string _servicesSearchQuery = string.Empty;
        private int _servicesSnapshotSignature = int.MinValue;
        private string _eventsSearchQuery = string.Empty;
        private int _eventsSnapshotSignature = int.MinValue;

        public FrameworkPanels(DebuggerOverlay overlay)
        {
            _overlay = overlay;
            _servicesDashboard = overlay.GetRequiredDashboard(overlay.ServicesDashboardPath);
            _eventsDashboard = overlay.GetRequiredDashboard(overlay.EventsDashboardPath);
            CacheServicesNodes();
            CacheEventsNodes();
        }

        public void Register(Action<IDebugPanel> register)
        {
            register(new DebuggerPanel("Framework/Services", "框架", "Services", RefreshServicesDashboard, _servicesDashboard));
            register(new DebuggerPanel("Framework/Events", "框架", "Events", RefreshEventsDashboard, _eventsDashboard));
        }

        public void ConnectSignals()
        {
            _servicesSearch!.TextChanged += OnServicesSearchChanged;
            _servicesSearch.TextSubmitted += OnServicesSearchSubmitted;
            _servicesTree!.ItemSelected += OnServiceItemSelected;
            _eventsSearch!.TextChanged += OnEventsSearchChanged;
            _eventsSearch.TextSubmitted += OnEventsSearchSubmitted;
            _eventsTree!.ItemSelected += OnEventItemSelected;
            _eventCaptureToggle!.Pressed += OnEventCapturePressed;
        }

        public void DisconnectSignals()
        {
            StopEventCapture();
            if (IsInstanceValid(_servicesSearch))
            {
                _servicesSearch.TextChanged -= OnServicesSearchChanged;
                _servicesSearch.TextSubmitted -= OnServicesSearchSubmitted;
            }
            if (IsInstanceValid(_servicesTree))
                _servicesTree.ItemSelected -= OnServiceItemSelected;
            if (IsInstanceValid(_eventsSearch))
            {
                _eventsSearch.TextChanged -= OnEventsSearchChanged;
                _eventsSearch.TextSubmitted -= OnEventsSearchSubmitted;
            }
            if (IsInstanceValid(_eventsTree))
                _eventsTree.ItemSelected -= OnEventItemSelected;
            if (IsInstanceValid(_eventCaptureToggle))
                _eventCaptureToggle.Pressed -= OnEventCapturePressed;
        }

        public void ReleaseInactiveFocus(IDebugPanel page)
        {
            if (!IsServices(page) && IsInstanceValid(_servicesSearch))
                _servicesSearch.ReleaseFocus();
            if (!IsEvents(page))
            {
                StopEventCapture();
                if (IsInstanceValid(_eventsSearch))
                    _eventsSearch.ReleaseFocus();
            }
        }

        private void CacheServicesNodes()
        {
            _servicesSearch = GetServicesNode<LineEdit>("Search");
            _servicesContractsValue = GetServicesNode<Label>("Summary/ContractsCard/Content/Value");
            _servicesImplementationsValue =
                GetServicesNode<Label>("Summary/ImplementationsCard/Content/Value");
            _servicesMatchStatus = GetServicesNode<Label>("MatchStatus");
            _servicesTree = GetServicesNode<Tree>("ServiceList");
            _servicesSelectionDetail = GetServicesNode<Label>("SelectionDetail");
            _servicesTree.SetColumnTitle(0, "服务接口");
            _servicesTree.SetColumnTitle(1, "实现");
            _servicesTree.SetColumnExpand(0, true);
            _servicesTree.SetColumnExpand(1, true);
        }

        private T GetServicesNode<T>(string path) where T : Node
        {
            T? node = _servicesDashboard.GetNodeOrNull<T>(path);
            return IsInstanceValid(node)
                ? node
                : throw new InvalidOperationException($"DebuggerServices 场景缺少节点：{path}");
        }

        private void CacheEventsNodes()
        {
            _eventsSearch = GetEventsNode<LineEdit>("Search");
            _eventsTypesValue = GetEventsNode<Label>("Summary/TypesCard/Content/Value");
            _eventsListenersValue = GetEventsNode<Label>("Summary/ListenersCard/Content/Value");
            _eventsMatchStatus = GetEventsNode<Label>("MatchStatus");
            _eventsTree = GetEventsNode<Tree>("EventList");
            _eventCaptureToggle = GetEventsNode<Button>("Capture/Toggle");
            _eventCaptureStatus = GetEventsNode<Label>("Capture/Status");
            _eventsSelectionDetail = GetEventsNode<Label>("SelectionDetail");
            _eventsListenerSourcesStatus = GetEventsNode<Label>("ListenerSourcesStatus");
            _eventsListenerSourcesTree = GetEventsNode<Tree>("ListenerSources");
            _eventsTree.SetColumnTitle(0, "事件");
            _eventsTree.SetColumnTitle(1, "监听器");
            _eventsTree.SetColumnExpand(0, true);
            _eventsTree.SetColumnExpand(1, false);
            _eventsTree.SetColumnCustomMinimumWidth(1, 72);
            _eventsListenerSourcesTree.SetColumnTitle(0, "监听方法");
            _eventsListenerSourcesTree.SetColumnTitle(1, "方式");
            _eventsListenerSourcesTree.SetColumnTitle(2, "Owner");
            _eventsListenerSourcesTree.SetColumnTitle(3, "优先级");
            _eventsListenerSourcesTree.SetColumnTitle(4, "已注册");
            _eventsListenerSourcesTree.SetColumnExpand(0, true);
            _eventsListenerSourcesTree.SetColumnExpand(1, false);
            _eventsListenerSourcesTree.SetColumnExpand(2, true);
            _eventsListenerSourcesTree.SetColumnExpand(3, false);
            _eventsListenerSourcesTree.SetColumnExpand(4, false);
            _eventsListenerSourcesTree.SetColumnCustomMinimumWidth(1, 72);
            _eventsListenerSourcesTree.SetColumnCustomMinimumWidth(3, 64);
            _eventsListenerSourcesTree.SetColumnCustomMinimumWidth(4, 72);
        }

        private T GetEventsNode<T>(string path) where T : Node
        {
            T? node = _eventsDashboard.GetNodeOrNull<T>(path);
            return IsInstanceValid(node)
                ? node
                : throw new InvalidOperationException($"DebuggerEvents 场景缺少节点：{path}");
        }


        private void OnServicesSearchChanged(string text)
        {
            _servicesSearchQuery = text.Trim();
            _servicesSnapshotSignature = int.MinValue;
            if (_overlay._selectedPage is { } selected && IsServices(selected))
                _overlay.RefreshDebugger(force: true);
        }

        private void OnServicesSearchSubmitted(string text)
        {
            _servicesSearchQuery = text.Trim();
            if (IsInstanceValid(_servicesSearch))
                _servicesSearch.ReleaseFocus();
        }

        private void OnServiceItemSelected()
        {
            if (!IsInstanceValid(_servicesTree) || !IsInstanceValid(_servicesSelectionDetail))
                return;

            TreeItem? item = _servicesTree.GetSelected();
            _servicesSelectionDetail.Text = item is null
                ? "选择服务查看完整注册关系"
                : item.GetMetadata(0).AsString();
        }

        private void OnEventsSearchChanged(string text)
        {
            _eventsSearchQuery = text.Trim();
            _eventsSnapshotSignature = int.MinValue;
            if (_overlay._selectedPage is { } selected && IsEvents(selected))
                _overlay.RefreshDebugger(force: true);
        }

        private void OnEventsSearchSubmitted(string text)
        {
            _eventsSearchQuery = text.Trim();
            if (IsInstanceValid(_eventsSearch))
                _eventsSearch.ReleaseFocus();
        }

        private void OnEventCapturePressed()
        {
            if (!_overlay._expanded || _overlay._selectedPage is not { } page || !IsEvents(page))
                return;
            if (_eventCapture is { IsActive: true })
                StopEventCapture();
            else
            {
                _eventCapture = EventChannel.StartDebugCapture();
                _eventsTree!.Columns = 3;
                _eventsTree.SetColumnTitle(2, "发布 / 无回调 / 成功 / 失败");
                _eventsTree.SetColumnCustomMinimumWidth(2, 158);
                _eventsTree.SetColumnExpand(2, false);
                _eventsSnapshotSignature = int.MinValue;
            }
            _overlay.RefreshDebugger(force: true);
        }

        public void StopEventCapture()
        {
            if (_eventCapture is { IsActive: true } capture)
                EventChannel.StopDebugCapture(capture);
        }

        private void RefreshEventCapture()
        {
            if (_eventCapture is not { } capture)
                return;
            _eventCaptureToggle!.Text = capture.IsActive ? "停止采集" : "开始采集";
            string state = capture.IsActive ? "采集中" : "已停止";
            string status = $"{state} · {capture.Counts.Count}/{EventChannel.EventDebugCapture.MaxTypes} 类";
            if (capture.OmittedPublications > 0)
                status += $" · 省略 {capture.OmittedPublications} 次发布";
            _eventCaptureStatus!.Text = status;
            _eventCaptureStatus.TooltipText = status;
            if (_renderedCapturePublications == capture.RecordedPublications)
                return;
            _renderedCapturePublications = capture.RecordedPublications;
            foreach ((Type type, TreeItem row) in _eventCaptureRows)
            {
                EventChannel.EventDebugCounts counts = capture.Counts[type];
                row.SetText(2, $"{counts.Publications} / {counts.WithoutCallbacks} / " +
                    $"{counts.SuccessfulCallbacks} / {counts.FailedCallbacks}");
            }
        }

        private void OnEventItemSelected()
        {
            if (!IsInstanceValid(_eventsTree) || !IsInstanceValid(_eventsSelectionDetail))
                return;

            TreeItem? item = _eventsTree.GetSelected();
            _selectedEventTypeName = item?.GetMetadata(0).AsString() ?? string.Empty;
            _eventsSelectionDetail.Text = item is null
                ? "选择事件查看完整类型名"
                : _selectedEventTypeName;
            RefreshEventListenerSources();
        }


        private void RefreshServicesDashboard()
        {
            if (!IsInstanceValid(_servicesContractsValue) ||
                !IsInstanceValid(_servicesImplementationsValue) ||
                !IsInstanceValid(_servicesMatchStatus) ||
                !IsInstanceValid(_servicesTree) ||
                !IsInstanceValid(_servicesSelectionDetail))
            {
                return;
            }

            Services.ServiceDebugEntry[] services = Services.GetDebugSnapshot();
            var implementationTypes = new HashSet<Type>();
            var signature = new HashCode();
            signature.Add(_servicesSearchQuery, StringComparer.OrdinalIgnoreCase);
            int matchingCount = 0;
            for (int index = 0; index < services.Length; index++)
            {
                Services.ServiceDebugEntry entry = services[index];
                implementationTypes.Add(entry.ImplementationType);
                signature.Add(entry.ServiceType);
                signature.Add(entry.ImplementationType);
                if (MatchesServiceSearch(entry))
                    matchingCount++;
            }

            _servicesContractsValue.Text = services.Length.ToString(CultureInfo.InvariantCulture);
            _servicesImplementationsValue.Text =
                implementationTypes.Count.ToString(CultureInfo.InvariantCulture);
            _servicesMatchStatus.Text = string.IsNullOrEmpty(_servicesSearchQuery)
                ? $"全部 {services.Length} 个注册接口"
                : $"找到 {matchingCount} / {services.Length} 个注册接口";

            int snapshotSignature = signature.ToHashCode();
            if (_servicesSnapshotSignature == snapshotSignature)
                return;

            _servicesSnapshotSignature = snapshotSignature;
            _servicesTree.Clear();
            _servicesSelectionDetail.Text = "选择服务查看完整注册关系";
            TreeItem root = _servicesTree.CreateItem();
            for (int index = 0; index < services.Length; index++)
            {
                Services.ServiceDebugEntry entry = services[index];
                if (!MatchesServiceSearch(entry))
                    continue;

                string serviceName = entry.ServiceType.FullName ?? entry.ServiceType.Name;
                string implementationName =
                    entry.ImplementationType.FullName ?? entry.ImplementationType.Name;
                TreeItem item = _servicesTree.CreateItem(root);
                item.SetText(0, entry.ServiceType.Name);
                item.SetText(1, entry.ImplementationType.Name);
                item.SetTooltipText(0, serviceName);
                item.SetTooltipText(1, implementationName);
                item.SetMetadata(0, $"{serviceName} → {implementationName}");
            }
        }

        private bool MatchesServiceSearch(Services.ServiceDebugEntry entry)
        {
            if (string.IsNullOrEmpty(_servicesSearchQuery))
                return true;

            return TypeMatchesSearch(entry.ServiceType, _servicesSearchQuery) ||
                TypeMatchesSearch(entry.ImplementationType, _servicesSearchQuery);
        }

        private static bool TypeMatchesSearch(Type type, string query)
        {
            return type.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (type.FullName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        private void RefreshEventsDashboard()
        {
            if (!IsInstanceValid(_eventsTypesValue) ||
                !IsInstanceValid(_eventsListenersValue) ||
                !IsInstanceValid(_eventsMatchStatus) ||
                !IsInstanceValid(_eventsTree) ||
                !IsInstanceValid(_eventsSelectionDetail) ||
                !IsInstanceValid(_eventsListenerSourcesStatus) ||
                !IsInstanceValid(_eventsListenerSourcesTree))
            {
                return;
            }

            EventChannel.EventDebugEntry[] events = EventChannel.GetDebugSnapshot(_eventCapture);
            int listenerCount = 0;
            int matchingCount = 0;
            var signature = new HashCode();
            signature.Add(_eventsSearchQuery, StringComparer.OrdinalIgnoreCase);
            signature.Add(_eventCapture?.Counts.Count);
            for (int i = 0; i < events.Length; i++)
            {
                EventChannel.EventDebugEntry entry = events[i];
                listenerCount += entry.ListenerCount;
                signature.Add(entry.EventType);
                signature.Add(entry.ListenerCount);
                if (MatchesEventSearch(entry.EventType))
                    matchingCount++;
            }

            _eventsTypesValue.Text = events.Length.ToString(CultureInfo.InvariantCulture);
            _eventsListenersValue.Text = listenerCount.ToString(CultureInfo.InvariantCulture);
            _eventsMatchStatus.Text = string.IsNullOrEmpty(_eventsSearchQuery)
                ? $"全部 {events.Length} 个事件类型"
                : $"找到 {matchingCount} / {events.Length} 个事件类型";

            int snapshotSignature = signature.ToHashCode();
            if (_eventsSnapshotSignature == snapshotSignature)
            {
                RefreshEventCapture();
                RefreshEventListenerSources();
                return;
            }

            _eventsSnapshotSignature = snapshotSignature;
            _eventsTree.Clear();
            _eventCaptureRows.Clear();
            _renderedCapturePublications = -1;
            TreeItem root = _eventsTree.CreateItem();
            bool restoredSelection = false;
            for (int index = 0; index < events.Length; index++)
            {
                EventChannel.EventDebugEntry entry = events[index];
                if (!MatchesEventSearch(entry.EventType))
                    continue;

                string eventTypeName = entry.EventType.FullName ?? entry.EventType.Name;
                TreeItem item = _eventsTree.CreateItem(root);
                item.SetText(0, entry.EventType.Name);
                item.SetText(1, entry.ListenerCount.ToString(CultureInfo.InvariantCulture));
                item.SetTextAlignment(1, HorizontalAlignment.Center);
                item.SetTooltipText(0, eventTypeName);
                item.SetMetadata(0, eventTypeName);
                if (_eventCapture is { } capture)
                {
                    item.SetTextAlignment(2, HorizontalAlignment.Right);
                    if (capture.Counts.ContainsKey(entry.EventType))
                        _eventCaptureRows.Add(entry.EventType, item);
                    else
                        item.SetText(2, "—");
                }
                if (eventTypeName == _selectedEventTypeName)
                {
                    item.Select(0);
                    restoredSelection = true;
                }
            }

            if (!restoredSelection)
                _selectedEventTypeName = string.Empty;
            _eventsSelectionDetail.Text = restoredSelection
                ? _selectedEventTypeName
                : "选择事件查看完整类型名";
            RefreshEventCapture();
            RefreshEventListenerSources();
        }

        private void RefreshEventListenerSources()
        {
            if (!IsInstanceValid(_eventsListenerSourcesStatus) ||
                !IsInstanceValid(_eventsListenerSourcesTree))
            {
                return;
            }

            _eventsListenerSourcesTree.Clear();
            TreeItem root = _eventsListenerSourcesTree.CreateItem();
            if (string.IsNullOrEmpty(_selectedEventTypeName))
            {
                _eventsListenerSourcesStatus.Text = "选择事件查看监听来源";
                return;
            }

            EventChannel.EventDebugEntry[] events = EventChannel.GetDebugSnapshot(_eventCapture);
            Type? selectedEventType = null;
            int totalListenerCount = 0;
            for (int index = 0; index < events.Length; index++)
            {
                Type eventType = events[index].EventType;
                if ((eventType.FullName ?? eventType.Name) != _selectedEventTypeName)
                    continue;

                selectedEventType = eventType;
                totalListenerCount = events[index].ListenerCount;
                break;
            }

            if (selectedEventType is null)
            {
                _selectedEventTypeName = string.Empty;
                _eventsListenerSourcesStatus.Text = "选择事件查看监听来源";
                return;
            }

            EventChannel.EventDebugListenerEntry[] listeners =
                EventChannel.GetDebugListenerSnapshot(selectedEventType);
            _eventsListenerSourcesStatus.Text = totalListenerCount > EventChannel.MaxDebugListenerEntries
                ? $"监听来源 {totalListenerCount}，显示前 {EventChannel.MaxDebugListenerEntries}"
                : $"监听来源 {totalListenerCount} / 上限 {EventChannel.MaxDebugListenerEntries}";

            for (int index = 0; index < listeners.Length; index++)
            {
                EventChannel.EventDebugListenerEntry entry = listeners[index];
                string owner = entry.OwnerInstanceId == 0
                    ? entry.OwnerName
                    : $"{entry.OwnerName} #{entry.OwnerInstanceId}";
                TreeItem item = _eventsListenerSourcesTree.CreateItem(root);
                item.SetText(0, entry.HandlerDisplayName);
                item.SetText(1, entry.RegistrationKind.ToString());
                item.SetText(2, owner);
                item.SetText(3, entry.Priority.ToString(CultureInfo.InvariantCulture));
                item.SetText(4, FormatEventListenerAge(entry.Age));
                item.SetTooltipText(0, entry.HandlerFullName);
                item.SetTooltipText(2, string.IsNullOrEmpty(entry.OwnerPath) ? owner : entry.OwnerPath);
                item.SetTextAlignment(1, HorizontalAlignment.Center);
                item.SetTextAlignment(3, HorizontalAlignment.Center);
                item.SetTextAlignment(4, HorizontalAlignment.Right);
            }
        }

        private static string FormatEventListenerAge(TimeSpan age)
        {
            return age.TotalSeconds < 1d
                ? $"{Math.Max(0d, age.TotalMilliseconds).ToString("0", CultureInfo.InvariantCulture)} ms"
                : $"{age.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s";
        }

        private bool MatchesEventSearch(Type eventType)
        {
            if (string.IsNullOrEmpty(_eventsSearchQuery))
                return true;

            return eventType.Name.Contains(_eventsSearchQuery, StringComparison.OrdinalIgnoreCase) ||
                (eventType.FullName?.Contains(
                    _eventsSearchQuery,
                    StringComparison.OrdinalIgnoreCase) ?? false);
        }
    }
}
#endif
