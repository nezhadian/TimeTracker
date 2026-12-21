using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.Views;

namespace TimeTracker.ViewModels;

public partial class MainViewModel : ObservableObject
{
    readonly TimeStore _store;
    readonly SessionClock _clock;
    readonly AlarmPlayer _alarm;
    int _suppress;
    bool _alarmRunning;
    bool _completionPromptShown;
    bool _sessionCompleteAlerted;
    bool _promptingReason;
    bool _promptingBirthDate;
    bool _birthDatePrompted;
    LifeCalendar? _lifeCalendar;

    public MainViewModel(TimeStore store, SessionClock clock, AlarmPlayer alarm)
    {
        _store = store;
        _clock = clock;
        _alarm = alarm;
        BreakMinutesText = "5";
        ProjectEditor = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
        SelectedProjectEdit = ProjectEditor.Projects.FirstOrDefault();
        LoadTasks();
        RefreshDashboard();
    }

    public SettingsViewModel ProjectEditor { get; }

    public ObservableCollection<DashboardPhraseCard> DashboardCards { get; } = [];

    public ObservableCollection<Project> TaskProjects { get; } = [];

    public ObservableCollection<TaskNavItem> TaskNavItems { get; } = [];

    public ObservableCollection<TaskEdit> TaskRows { get; } = [];

    public ObservableCollection<TaskEdit> CompletedTaskRows { get; } = [];

    public ObservableCollection<JournalListItem> JournalEntries { get; } = [];

    readonly List<ProjectTask> _tasks = [];
    int _taskLoad;
    bool _keepDashboardPhrases;
    DateOnly _journalToday;
    DateOnly _journalDate;
    string _savedJournalTitle = "";
    string _savedJournalBody = "";
    bool _journalDirty;
    int _journalLoad;
    Microsoft.UI.Dispatching.DispatcherQueueTimer? _journalSaveTimer;

    public XamlRoot? DialogXamlRoot { get; set; }

    public ObservableCollection<Project> Projects { get; } = [];

    public ObservableCollection<SavedReasonItem> SavedBreakReasons { get; } = [];

    public ObservableCollection<OverviewProjectItem> OverviewProjects { get; } = [];

    public HistoryCalendarYear? HistoryYear { get; private set; }

    public int HistoryRevision { get; private set; }

    public long HistoryWeekGoalSeconds { get; private set; } = 50 * 3600;

    public IReadOnlyList<HistoryWeekShare> HistoryWeekShares { get; private set; } = [];

    public DateOnly? HistoryScrollDate
    {
        get
        {
            if (_displayedHistoryYear == 0)
                return null;
            if (_historyToday.Year == _displayedHistoryYear)
                return _historyToday;
            var selected = SelectedHistoryDay?.Date;
            return selected?.Year == _displayedHistoryYear ? selected : null;
        }
    }

    public ObservableCollection<HistoryEvent> HistoryEvents { get; } = [];

    public ObservableCollection<HistoryEvent> NotLoggedEvents { get; } = [];

    public ObservableCollection<HistoryStopTotal> HistoryStops { get; } = [];

    public ObservableCollection<HistoryProjectTotal> HistoryProjects { get; } = [];

    public ObservableCollection<OverviewProjectItem> HistoryOverviewProjects { get; } = [];

    public IReadOnlyList<RingSegment> RingSegments { get; private set; } = [];

    public IReadOnlyList<RingSegment> HistoryOverviewSegments { get; private set; } = [];

    public IReadOnlyList<HistoryBarSegment> HistoryBarItems { get; private set; } = [];

    string _historyStamp = "";
    readonly HashSet<DateOnly> _loggedHistoryDays = [];
    Dictionary<DateOnly, HistoryDayLog> _historyLogs = [];
    bool _historyLogsLoaded;
    int _historyLogCount;
    List<int> _historyYears = [];
    int _displayedHistoryYear;
    int _historyLoad;
    int _historyAccuracySeconds = 180;
    double _historyFallbackGoal = 12;
    DateOnly _historyToday;

    [ObservableProperty]
    public partial Project? SelectedProject { get; set; }

    [ObservableProperty]
    public partial string RemainingText { get; set; } = "40:00";

    [ObservableProperty]
    public partial double ElapsedFraction { get; set; }

    [ObservableProperty]
    public partial string SessionStatus { get; set; } = "";

    [ObservableProperty]
    public partial string PrimaryGlyph { get; set; } = "\uE768";

    [ObservableProperty]
    public partial string PrimaryToolTip { get; set; } = "Start";

    [ObservableProperty]
    public partial bool CanToggleSession { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowResetButton { get; set; }

    [ObservableProperty]
    public partial string GoalCenterText { get; set; } = "12h";

    [ObservableProperty]
    public partial string GoalHoursNumber { get; set; } = "12";

    [ObservableProperty]
    public partial string HistoryGoalHoursNumber { get; set; } = "12";

    [ObservableProperty]
    public partial string CompletedText { get; set; } = "Completed: 0 hours, 0 minutes";

    [ObservableProperty]
    public partial bool ShowDailyOverview { get; set; }

    [ObservableProperty]
    public partial bool ShowRingLabels { get; set; }

    [ObservableProperty]
    public partial string BreakMinutesText { get; set; } = "5";

    [ObservableProperty]
    public partial string BreakReason { get; set; } = "";

    [ObservableProperty]
    public partial string BreakRemainingText { get; set; } = "";

    [ObservableProperty]
    public partial string BreakButtonText { get; set; } = "Start break";

    [ObservableProperty]
    public partial bool BreakFieldsEnabled { get; set; } = true;

    [ObservableProperty]
    public partial string ErrorText { get; set; } = "";

    [ObservableProperty]
    public partial bool ShowHistory { get; set; }

    [ObservableProperty]
    public partial bool ShowLifeCalendar { get; set; }

    [ObservableProperty]
    public partial bool ShowProjects { get; set; }

    [ObservableProperty]
    public partial bool ShowDashboard { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowTasks { get; set; }

    [ObservableProperty]
    public partial TaskNavItem? SelectedTaskNav { get; set; }

    [ObservableProperty]
    public partial Project? SelectedTaskProject { get; set; }

    [ObservableProperty]
    public partial bool HasCompletedTasks { get; set; }

    [ObservableProperty]
    public partial string NewTaskTitle { get; set; } = "";

    [ObservableProperty]
    public partial bool ShowJournal { get; set; }

    [ObservableProperty]
    public partial JournalListItem? SelectedJournalEntry { get; set; }

    [ObservableProperty]
    public partial string JournalTitle { get; set; } = "";

    [ObservableProperty]
    public partial string JournalBody { get; set; } = "";

    [ObservableProperty]
    public partial bool HasDashboardCards { get; set; }

    [ObservableProperty]
    public partial ProjectEdit? SelectedProjectEdit { get; set; }

    [ObservableProperty]
    public partial string LifeCalendarSummaryText { get; set; } = "";

    [ObservableProperty]
    public partial string LifeCalendarProgressText { get; set; } = "";

    [ObservableProperty]
    public partial string LifeCalendarLegendText { get; set; } = "";

    [ObservableProperty]
    public partial HistoryDayItem? SelectedHistoryDay { get; set; }

    [ObservableProperty]
    public partial string HistoryDateText { get; set; } = "History";

    [ObservableProperty]
    public partial string HistoryYearText { get; set; } = "";

    [ObservableProperty]
    public partial bool CanGoToPreviousHistoryYear { get; set; }

    [ObservableProperty]
    public partial bool CanGoToNextHistoryYear { get; set; }

    [ObservableProperty]
    public partial bool ShowHistoryWeek { get; set; }

    [ObservableProperty]
    public partial string HistorySummaryText { get; set; } = "Select a day to see its log.";

    [ObservableProperty]
    public partial string HistoryWeekGoalLabel { get; set; } = "0/50 hours";

    [ObservableProperty]
    public partial bool HasHistoryEvents { get; set; }

    [ObservableProperty]
    public partial bool ShowStopHistory { get; set; }

    [ObservableProperty]
    public partial bool ShowNotLoggedHistory { get; set; }

    [ObservableProperty]
    public partial bool HasNotLoggedEvents { get; set; }

    [ObservableProperty]
    public partial bool HasHistoryStops { get; set; }

    [ObservableProperty]
    public partial bool IsForceWork { get; set; }

    DateTimeOffset _forceWorkUntil;
    DateOnly _overviewDate;
    DateOnly _cachedYesterday;
    bool _yesterdayLoaded;
    readonly HashSet<string> _workedYesterday = [];

    public bool ShowFocus => !ShowHistory && !ShowLifeCalendar && !ShowProjects && !ShowDashboard && !ShowTasks && !ShowJournal;

    public bool HasSelectedTaskProject => SelectedTaskNav is not null;

    public bool CanAddTask => SelectedTaskNav is { IsAll: false, Project: not null };

    public string TaskPaneTitle => SelectedTaskNav?.Name ?? "";

    public bool HasSelectedProjectEdit => SelectedProjectEdit is not null;

    public bool HasBirthDate => _store.Settings.DateOfBirth is not null;

    public LifeCalendar? LifeCalendar
    {
        get => _lifeCalendar;
        private set
        {
            if (ReferenceEquals(_lifeCalendar, value))
                return;
            _lifeCalendar = value;
            OnPropertyChanged();
        }
    }

    public bool ShowHistoryDay => SelectedHistoryDay is not null && !ShowHistoryWeek;

    public bool ShowEmptyDayLog => ShowHistoryDay && !HasHistoryEvents;

    public bool ShowAllHistoryLogs => HasHistoryEvents && !ShowStopHistory && !ShowNotLoggedHistory;

    public bool ShowStopHistoryLogs => HasHistoryEvents && ShowStopHistory;

    public bool ShowNotLoggedLog => HasHistoryEvents && ShowNotLoggedHistory;

    public bool ShowEmptyNotLoggedLog => ShowNotLoggedLog && !HasNotLoggedEvents;

    public bool ShowStopChart => ShowStopHistoryLogs && HasHistoryStops;

    public bool ShowEmptyStopLog => ShowStopHistoryLogs && !HasHistoryStops;

    public bool HasSelectedHistoryDay => SelectedHistoryDay is not null;

    public void Start()
    {
        var wasRunning = _store.LoadState().Session?.SliceStart is not null;
        _clock.Restore(DateTimeOffset.Now);
        RestoreForceWork(DateTimeOffset.Now);
        _store.ImportBreakReasonsFromHistory();
        ReloadProjects();
        ReloadBreakReasons();
        LoadTasks();
        Refresh();
        if (wasRunning && _clock.IsSessionComplete)
            AlertSessionCompleted();
        else if (_clock.IsSessionComplete)
            _sessionCompleteAlerted = true;
        _ = PromptIfSessionCompletedAsync();
    }

    public void Tick()
    {
        var now = DateTimeOffset.Now;
        if (IsForceWork && now >= _forceWorkUntil)
        {
            IsForceWork = false;
            _clock.SetForceWorkUntil(null, now);
        }
        var wasActive = IsLive;
        var wasComplete = _clock.IsSessionComplete;
        try
        {
            _clock.CatchUp(now);
            if (wasActive || IsLive)
                _clock.Persist(now);
            ErrorText = "";
        }
        catch (Exception ex)
        {
            ErrorText = "Couldn't save the session. " + ex.Message;
        }

        AlertIfSessionJustCompleted(wasComplete);
        StartAlarmIfDue();
        Refresh();
        RefreshHistoryLive(now);
        if (ShowJournal && TimeMath.LocalDate(now) != _journalToday)
            LoadJournalPage();
        RefreshLifeCalendarLive(now);
        _ = PromptIfSessionCompletedAsync();
    }

    public void Flush()
    {
        if (!IsLive)
            return;
        try
        {
            _clock.Persist(DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            ErrorText = "Couldn't save the session. " + ex.Message;
        }
    }

    [RelayCommand]
    async Task ToggleSession()
    {
        if (IsForceWork)
            return;

        var now = DateTimeOffset.Now;
        var project = SelectedProject;
        if (project is null)
            return;

        if (_clock.IsRunning)
        {
            _clock.Pause(now);
        }
        else if (_clock.IsPaused)
        {
            if (!await ResumeAsync(now))
                return;
            if (_clock.State.Session is null)
                _clock.StartSession(project, SessionSeconds(project), DateTimeOffset.Now);
        }
        else if (_clock.IsBreakActive)
        {
            return;
        }
        else
        {
            _clock.StartSession(project, SessionSeconds(project), now);
        }

        Refresh();
    }

    [RelayCommand]
    async Task SubmitPauseReason()
    {
        if (IsForceWork || _promptingReason || !_clock.IsPaused || _clock.IsBreakActive)
            return;

        var reason = await AskReasonAsync(endingSession: false, keepPaused: true);
        if (reason is null)
            return;

        if (_clock.CommitPauseAndStayPaused(DateTimeOffset.Now, reason.Text, reason.Project, reason.Parts) == ClockAction.Done)
            Refresh();
    }

    [RelayCommand]
    async Task EndSession()
    {
        if (_promptingReason || IsForceWork)
            return;

        var now = DateTimeOffset.Now;
        var threshold = ThresholdSeconds;
        var action = _clock.EndSession(now, null, threshold);
        if (action == ClockAction.NeedReason)
        {
            var reason = await AskReasonAsync(endingSession: true);
            if (reason is null)
                return;
            action = _clock.EndSession(DateTimeOffset.Now, reason.Text, threshold, reason.Project, reason.Parts);
        }

        if (action == ClockAction.Done)
        {
            ReloadProjects();
            Refresh();
        }
    }

    [RelayCommand]
    async Task OpenSettings()
    {
        if (IsForceWork)
            return;

        var activeId = _clock.State.Session?.ProjectId;
        var window = new SettingsWindow(_store, firstRun: false, activeId);
        if (await window.ShowModalAsync())
            ApplySavedSettings();
    }

    [RelayCommand]
    void AddProject()
    {
        ProjectEditor.AddProjectCommand.Execute(null);
        SelectedProjectEdit = ProjectEditor.Projects.LastOrDefault();
    }

    [RelayCommand]
    void RemoveSelectedProject()
    {
        var row = SelectedProjectEdit;
        if (row is null)
            return;

        var index = ProjectEditor.Projects.IndexOf(row);
        ProjectEditor.ActiveProjectId = _clock.State.Session?.ProjectId;
        ProjectEditor.RemoveProjectCommand.Execute(row);
        if (ProjectEditor.Projects.Contains(row))
            return;

        var next = index >= ProjectEditor.Projects.Count ? ProjectEditor.Projects.Count - 1 : index;
        SelectedProjectEdit = next >= 0 ? ProjectEditor.Projects[next] : null;
    }

    [RelayCommand]
    void AddPhrase() => SelectedProjectEdit?.Phrases.Add(new PhraseEdit());

    [RelayCommand]
    void RemovePhrase(PhraseEdit? phrase)
    {
        if (phrase is null || SelectedProjectEdit is null)
            return;
        SelectedProjectEdit.Phrases.Remove(phrase);
    }

    [RelayCommand]
    void SaveProjects() => SaveProjectDrafts();

    public void SaveProjectDrafts()
    {
        ProjectEditor.ActiveProjectId = _clock.State.Session?.ProjectId;
        if (!ProjectEditor.TrySaveProjects())
            return;
        ApplySavedSettings();
    }

    public void ShowPage(string? tag)
    {
        var dashboard = tag == "dashboard";
        var history = tag == "history";
        var life = tag == "life";
        var projects = tag == "projects";
        var tasks = tag == "tasks";
        var journal = tag == "journal";

        if (dashboard)
            ShowDashboard = true;
        if (history)
            ShowHistory = true;
        if (life)
            ShowLifeCalendar = true;
        if (projects)
            ShowProjects = true;
        if (tasks)
            ShowTasks = true;
        if (journal)
            ShowJournal = true;

        if (!history)
            ShowHistory = false;
        if (!life)
            ShowLifeCalendar = false;
        if (!projects)
            ShowProjects = false;
        if (!dashboard)
            ShowDashboard = false;
        if (!tasks)
            ShowTasks = false;
        if (!journal)
            ShowJournal = false;
    }

    void ApplySavedSettings()
    {
        _keepDashboardPhrases = false;
        _clock.Restore(DateTimeOffset.Now);
        RestoreForceWork(DateTimeOffset.Now);
        ReloadProjects();
        ReloadBreakReasons();
        LoadTasks();
        Refresh();
        if (ShowDashboard)
            RefreshDashboard();
        if (ShowHistory)
        {
            _historyLogsLoaded = false;
            StartLoadHistory();
        }
        if (ShowLifeCalendar)
            LoadLifeCalendar();
        if (ShowJournal)
            LoadJournalPage();
    }

    public void RefreshDashboard() => SyncDashboard(TodaySlices(DateTimeOffset.Now), reshuffle: true);

    void RestoreForceWork(DateTimeOffset now)
    {
        if (_clock.State.ForceWorkUntil is DateTimeOffset until && now < until)
        {
            _forceWorkUntil = until;
            IsForceWork = true;
            return;
        }

        IsForceWork = false;
        if (_clock.State.ForceWorkUntil is not null)
            _clock.SetForceWorkUntil(null, now);
    }

    [RelayCommand]
    void StartForceWork(DashboardPhraseCard? card)
    {
        if (IsForceWork || card is null)
            return;

        var project = _store.Settings.Projects.FirstOrDefault(item => item.Enabled && item.Id == card.ProjectId);
        if (project is null)
            return;

        var now = DateTimeOffset.Now;
        _clock.BeginForcedSession(project, SessionSeconds(project), now, TimeStore.NotLoggedReason);
        ReloadProjects();
        _forceWorkUntil = now.AddMinutes(5);
        _clock.SetForceWorkUntil(_forceWorkUntil, now);
        IsForceWork = true;
        Refresh();
        RefreshHistoryAfterLogChange();
    }

    [RelayCommand]
    void StartLongBreak() => StartPresetBreak(20, TimeStore.LongBreakReason);

    [RelayCommand]
    void StartShortBreak() => StartPresetBreak(10, TimeStore.ShortBreakReason);

    [RelayCommand]
    void StartOrCancelBreak()
    {
        if (IsForceWork)
            return;

        if (_clock.IsBreakActive)
        {
            _clock.CancelBreak(DateTimeOffset.Now);
            Refresh();
            return;
        }

        if (!int.TryParse(BreakMinutesText.Trim(), out var minutes) || minutes < 1 || minutes > 24 * 60)
        {
            ErrorText = "Break length needs to be a whole number of minutes.";
            return;
        }

        StartPresetBreak(minutes, BreakReason);
    }

    void StartPresetBreak(int minutes, string reason)
    {
        if (IsForceWork || _clock.IsBreakActive)
            return;

        ErrorText = "";
        _clock.StartBreak(minutes * 60, reason, DateTimeOffset.Now);
        _store.RememberBreakReason(reason);
        ReloadBreakReasons();
        Refresh();
    }

    partial void OnSelectedProjectChanged(Project? value)
    {
        if (_suppress > 0 || value is null)
            return;

        _ = HandleProjectChangeAsync(value);
    }

    async Task HandleProjectChangeAsync(Project value)
    {
        if (IsForceWork)
        {
            RevertProject(_clock.State.Session?.ProjectId ?? value.Id);
            return;
        }

        var session = _clock.State.Session;
        if (session is null || session.ProjectId == value.Id)
            return;

        if (_promptingReason)
        {
            RevertProject(session.ProjectId);
            return;
        }

        var now = DateTimeOffset.Now;
        _clock.CatchUp(now);
        session = _clock.State.Session;
        if (session is null || session.ProjectId == value.Id)
            return;

        if (_clock.SessionElapsedSeconds(now) <= ThresholdSeconds)
        {
            _clock.MoveSessionToProject(value, now);
            ReloadProjects();
            Refresh();
            return;
        }

        var choice = await AskProjectChangeAsync(value.Name);
        if (choice is null)
        {
            RevertProject(session.ProjectId);
            return;
        }

        now = DateTimeOffset.Now;
        if (choice == ProjectChangeChoice.MoveElapsed)
            _clock.MoveSessionToProject(value, now);
        else
            _clock.RestartSessionOnProject(value, now);
        ReloadProjects();
        Refresh();
    }

    partial void OnShowHistoryChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFocus));
        if (value)
            StartLoadHistory();
    }

    partial void OnShowLifeCalendarChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFocus));
        if (!value)
            return;
        LoadLifeCalendar();
        _ = AskBirthDateIfMissingAsync();
    }

    partial void OnShowProjectsChanged(bool value) => OnPropertyChanged(nameof(ShowFocus));

    partial void OnShowTasksChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFocus));
        if (value)
            LoadTasks();
    }

    partial void OnShowJournalChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFocus));
        if (value)
            LoadJournalPage();
        else
            FlushJournal();
    }

    partial void OnSelectedJournalEntryChanged(JournalListItem? value)
    {
        if (_journalLoad > 0 || value is null || value.Date == _journalDate)
            return;
        OpenJournal(value.Date);
    }

    partial void OnJournalTitleChanged(string value)
    {
        var clean = value.Replace("\r", "").Replace("\n", "");
        if (clean != value)
        {
            JournalTitle = clean;
            return;
        }

        NoteJournalEdit();
    }

    partial void OnJournalBodyChanged(string value) => NoteJournalEdit();

    partial void OnSelectedTaskNavChanged(TaskNavItem? value)
    {
        SelectedTaskProject = value?.Project;
        OnPropertyChanged(nameof(HasSelectedTaskProject));
        OnPropertyChanged(nameof(CanAddTask));
        OnPropertyChanged(nameof(TaskPaneTitle));
        if (_taskLoad > 0)
            return;
        NewTaskTitle = "";
        FillTaskRows();
    }

    partial void OnShowDashboardChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowFocus));
        if (!value)
            return;
        if (_keepDashboardPhrases)
        {
            _keepDashboardPhrases = false;
            SyncDashboard(TodaySlices(DateTimeOffset.Now), reshuffle: false);
            return;
        }

        RefreshDashboard();
    }

    partial void OnSelectedProjectEditChanged(ProjectEdit? value) => OnPropertyChanged(nameof(HasSelectedProjectEdit));

    partial void OnSelectedHistoryDayChanged(HistoryDayItem? value)
    {
        OnPropertyChanged(nameof(ShowEmptyDayLog));
        OnPropertyChanged(nameof(ShowHistoryDay));
        OnPropertyChanged(nameof(HasSelectedHistoryDay));
        if (_suppress > 0)
            return;
        if (ShowHistoryWeek)
            LoadWeekSummary();
        else
            LoadTimeline();
    }

    partial void OnShowHistoryWeekChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowHistoryDay));
        OnPropertyChanged(nameof(ShowEmptyDayLog));
    }

    partial void OnHasHistoryEventsChanged(bool value) => NotifyHistoryLogVisibility();

    partial void OnShowStopHistoryChanged(bool value) => NotifyHistoryLogVisibility();

    partial void OnShowNotLoggedHistoryChanged(bool value) => NotifyHistoryLogVisibility();

    partial void OnHasNotLoggedEventsChanged(bool value) => NotifyHistoryLogVisibility();

    partial void OnHasHistoryStopsChanged(bool value) => NotifyHistoryLogVisibility();

    void NotifyHistoryLogVisibility()
    {
        OnPropertyChanged(nameof(ShowEmptyDayLog));
        OnPropertyChanged(nameof(ShowAllHistoryLogs));
        OnPropertyChanged(nameof(ShowStopHistoryLogs));
        OnPropertyChanged(nameof(ShowStopChart));
        OnPropertyChanged(nameof(ShowEmptyStopLog));
        OnPropertyChanged(nameof(ShowNotLoggedLog));
        OnPropertyChanged(nameof(ShowEmptyNotLoggedLog));
    }

    partial void OnShowDailyOverviewChanged(bool value)
    {
        if (_suppress > 0)
            return;
        _store.Settings.ShowDailyOverview = value;
        _store.SaveSettings(_store.Settings);
        _store.UpdateTodayGoals(DateOnly.FromDateTime(DateTime.Now));
        UpdateRing(DateTimeOffset.Now, TodaySlices(DateTimeOffset.Now));
    }

    void RevertProject(string projectId)
    {
        _suppress++;
        try
        {
            SelectedProject = Projects.FirstOrDefault(project => project.Id == projectId) ?? SelectedProject;
        }
        finally
        {
            _suppress--;
        }
    }

    async Task<ProjectChangeChoice?> AskProjectChangeAsync(string projectName)
    {
        if (DialogXamlRoot is null)
            return null;
        return await DialogService.AskProjectChangeAsync(DialogXamlRoot, projectName);
    }

    async Task<bool> ResumeAsync(DateTimeOffset now)
    {
        if (_promptingReason)
            return false;

        var threshold = ThresholdSeconds;
        var action = _clock.TryResume(now, null, threshold);
        if (action != ClockAction.NeedReason)
            return action == ClockAction.Done;

        var reason = await AskReasonAsync(endingSession: false);
        if (reason is null)
            return false;
        return _clock.TryResume(DateTimeOffset.Now, reason.Text, threshold, reason.Project, reason.Parts) == ClockAction.Done;
    }

    async Task PromptIfSessionCompletedAsync()
    {
        if (!_clock.IsSessionComplete)
        {
            _completionPromptShown = false;
            return;
        }

        if (IsForceWork || _promptingReason || _completionPromptShown || DialogXamlRoot is null)
            return;
        if (!_clock.PauseNeedsReason(DateTimeOffset.Now, ThresholdSeconds))
            return;

        _completionPromptShown = true;
        var reason = await AskReasonAsync(endingSession: false);
        if (reason is null)
            return;
        if (_clock.TryResume(DateTimeOffset.Now, reason.Text, ThresholdSeconds, reason.Project, reason.Parts) != ClockAction.Done)
            return;
        if (_clock.State.Session is null && SelectedProject is not null)
            _clock.StartSession(SelectedProject, SessionSeconds(SelectedProject), DateTimeOffset.Now);
        Refresh();
    }

    async Task<StopReasonChoice?> AskReasonAsync(bool endingSession, bool startNewSession = false, bool keepPaused = false)
    {
        if (DialogXamlRoot is null || _promptingReason)
            return null;

        _promptingReason = true;
        try
        {
            var now = DateTimeOffset.Now;
            var stoppedAt = _clock.State.Session?.PauseStart ?? now;
            var stoppedSeconds = TimeMath.SecondsBetween(stoppedAt, now);
            var reason = await DialogService.AskReasonAsync(
                DialogXamlRoot,
                endingSession,
                stoppedAt,
                stoppedSeconds,
                _store.ListBreakReasons(),
                _store.Settings.Projects.Where(project => project.Enabled).ToList(),
                startNewSession: startNewSession || (!endingSession && !keepPaused && _clock.IsSessionComplete),
                forgetReason: ForgetSavedBreakReason,
                keepPaused: keepPaused);
            if (reason is not null)
            {
                var remembered = false;
                foreach (var text in ReasonsToRemember(reason))
                {
                    _store.RememberBreakReason(text);
                    remembered = true;
                }

                if (remembered)
                    ReloadBreakReasons();
            }

            return reason;
        }
        finally
        {
            _promptingReason = false;
        }
    }

    static IEnumerable<string> ReasonsToRemember(StopReasonChoice reason)
    {
        if (reason.Parts.Count > 0)
        {
            foreach (var part in reason.Parts)
            {
                if (part.Project is null && !string.IsNullOrWhiteSpace(part.Text))
                    yield return part.Text;
            }

            yield break;
        }

        if (reason.Project is null && !string.IsNullOrWhiteSpace(reason.Text))
            yield return reason.Text;
    }

    void LoadTasks()
    {
        _taskLoad++;
        try
        {
            _tasks.Clear();
            if (_store.HasDataFolder)
                _tasks.AddRange(_store.LoadTasks());

            var selectedAll = SelectedTaskNav?.IsAll == true;
            var selectedId = SelectedTaskNav?.Id;
            TaskProjects.Clear();
            TaskNavItems.Clear();
            TaskNavItems.Add(TaskNavItem.All);
            foreach (var project in _store.Settings.Projects)
            {
                if (!project.Enabled)
                    continue;
                TaskProjects.Add(project);
                TaskNavItems.Add(TaskNavItem.From(project));
            }

            SelectedTaskNav = selectedAll
                ? TaskNavItem.All
                : TaskNavItems.FirstOrDefault(item => !item.IsAll && item.Id == selectedId)
                    ?? TaskNavItem.All;
        }
        finally
        {
            _taskLoad--;
        }

        FillTaskRows();
    }

    void FillTaskRows()
    {
        TaskRows.Clear();
        CompletedTaskRows.Clear();
        HasCompletedTasks = false;
        if (SelectedTaskNav is null)
            return;

        foreach (var task in VisibleTasks())
        {
            var project = FindTaskProject(task.ProjectId);
            var row = TaskEdit.From(
                task,
                project?.Name ?? "",
                project?.Color ?? "#9AA0A6",
                SelectedTaskNav.IsAll);
            if (task.IsCompleted)
                CompletedTaskRows.Add(row);
            else
                TaskRows.Add(row);
        }

        HasCompletedTasks = CompletedTaskRows.Count > 0;
    }

    IEnumerable<ProjectTask> VisibleTasks()
    {
        if (SelectedTaskNav is null)
            return [];

        if (!SelectedTaskNav.IsAll)
        {
            var projectId = SelectedTaskNav.Id;
            return _tasks.Where(item => item.ProjectId == projectId)
                .OrderBy(item => item.Order)
                .ThenBy(item => item.Id, StringComparer.Ordinal);
        }

        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < TaskProjects.Count; i++)
            order[TaskProjects[i].Id] = i;

        return _tasks
            .OrderBy(item => order.TryGetValue(item.ProjectId, out var index) ? index : int.MaxValue)
            .ThenBy(item => item.Order)
            .ThenBy(item => item.Id, StringComparer.Ordinal);
    }

    Project? FindTaskProject(string projectId)
        => TaskProjects.FirstOrDefault(project => project.Id == projectId)
            ?? _store.Settings.FindProject(projectId);

    public void TryAddTask(string? text)
    {
        if (SelectedTaskProject is null)
            return;

        var title = (text ?? NewTaskTitle).Trim();
        if (title.Length == 0)
            return;

        var projectId = SelectedTaskProject.Id;
        var task = new ProjectTask
        {
            Id = Guid.NewGuid().ToString("D"),
            ProjectId = projectId,
            Title = title,
            IsImportant = false,
            Order = NextTaskOrder(projectId)
        };
        _store.SaveTask(task);
        _tasks.Add(task);
        NewTaskTitle = "";
        if (SelectedTaskProject?.Id == projectId)
            FillTaskRows();
    }

    public string CommitTaskTitle(string id, string title)
    {
        var task = _tasks.FirstOrDefault(item => item.Id == id);
        if (task is null)
            return title.Trim();

        title = title.Trim();
        if (task.Title != title)
        {
            task.Title = title;
            _store.SaveTask(task);
            NoteTaskDashboardChange();
        }

        var row = FindTaskRow(id);
        if (row is not null && row.Title != title)
            row.Title = title;
        return title;
    }

    public void CommitTaskStar(string id, bool important)
    {
        var task = _tasks.FirstOrDefault(item => item.Id == id);
        if (task is null || task.IsImportant == important)
            return;

        task.IsImportant = important;
        _store.SaveTask(task);
        var row = FindTaskRow(id);
        if (row is not null && row.IsImportant != important)
            row.IsImportant = important;
        NoteTaskDashboardChange();
    }

    public void CommitTaskCompleted(string id, bool completed)
    {
        var task = _tasks.FirstOrDefault(item => item.Id == id);
        if (task is null || task.IsCompleted == completed)
            return;

        task.IsCompleted = completed;
        _store.SaveTask(task);
        FillTaskRows();
        NoteTaskDashboardChange();
    }

    [RelayCommand]
    void RemoveTask(TaskEdit? row)
    {
        if (row is null)
            return;

        _store.DeleteTask(row.Id);
        _tasks.RemoveAll(task => task.Id == row.Id);
        FillTaskRows();
        NoteTaskDashboardChange();
    }

    public void MoveTask(string taskId, string projectId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || string.IsNullOrWhiteSpace(projectId))
            return;
        if (TaskProjects.All(project => project.Id != projectId))
            return;
        if (!_store.MoveTask(taskId, projectId))
            return;

        var updated = _store.LoadTasks().FirstOrDefault(item => item.Id == taskId);
        var task = _tasks.FirstOrDefault(item => item.Id == taskId);
        if (task is not null && updated is not null)
        {
            task.ProjectId = updated.ProjectId;
            task.Order = updated.Order;
        }

        FillTaskRows();
        NoteTaskDashboardChange();
    }

    TaskEdit? FindTaskRow(string id)
        => TaskRows.FirstOrDefault(item => item.Id == id)
            ?? CompletedTaskRows.FirstOrDefault(item => item.Id == id);

    int NextTaskOrder(string projectId)
    {
        var order = 0;
        foreach (var task in _tasks)
        {
            if (task.ProjectId == projectId && task.Order >= order)
                order = task.Order + 1;
        }

        return order;
    }

    void NoteTaskDashboardChange()
    {
        _keepDashboardPhrases = true;
        if (ShowDashboard)
            SyncDashboard(TodaySlices(DateTimeOffset.Now), reshuffle: false);
    }

    void ReloadProjects()
    {
        _suppress++;
        try
        {
            var sessionProjectId = _clock.State.Session?.ProjectId;
            var selectedId = sessionProjectId ?? SelectedProject?.Id;
            Projects.Clear();
            foreach (var project in _store.Settings.Projects)
            {
                if (project.Enabled || project.Id == sessionProjectId)
                    Projects.Add(project);
            }

            if (selectedId is not null && Projects.All(project => project.Id != selectedId) && _clock.State.Session is { } session)
            {
                Projects.Add(new Project
                {
                    Id = session.ProjectId,
                    Name = session.ProjectName,
                    Color = session.ProjectColor
                });
            }

            SelectedProject = Projects.FirstOrDefault(project => project.Id == selectedId) ?? Projects.FirstOrDefault();
            ShowDailyOverview = _store.Settings.ShowDailyOverview;
            SyncOverviewProjects();
        }
        finally
        {
            _suppress--;
        }
    }

    void Refresh()
    {
        var now = DateTimeOffset.Now;
        var settings = _store.Settings;
        var session = _clock.State.Session;
        var slices = TodaySlices(now);

        if (session is null)
        {
            RemainingText = TimeMath.FormatCountdown(SessionSeconds(SelectedProject));
            ElapsedFraction = 0;
            SessionStatus = "";
            PrimaryGlyph = "\uE768";
            PrimaryToolTip = "Start";
            CanToggleSession = !_clock.IsBreakActive && SelectedProject is not null;
            ShowResetButton = false;
        }
        else
        {
            var remaining = _clock.SessionRemainingSeconds(now);
            RemainingText = TimeMath.FormatCountdown(TimeMath.CeilSeconds(remaining));
            var elapsed = _clock.SessionElapsedSeconds(now);
            ElapsedFraction = session.PlannedSeconds <= 0 ? 0 : Math.Clamp(elapsed / (double)session.PlannedSeconds, 0, 1);
            SessionStatus = _clock.IsBreakActive
                ? "On break"
                : _clock.IsSessionComplete
                    ? "Session complete"
                    : _clock.IsPaused ? "Paused" : "";
            PrimaryGlyph = _clock.IsRunning ? "\uE769" : "\uE768";
            PrimaryToolTip = _clock.IsRunning ? "Pause" : _clock.IsSessionComplete ? "Start new session" : "Resume";
            CanToggleSession = !_clock.IsBreakActive;
            ShowResetButton = _clock.IsPaused && !_clock.IsBreakActive;
        }

        GoalCenterText = TimeMath.FormatGoal(settings.DailyGoalHours);
        GoalHoursNumber = TimeMath.FormatGoalNumber(settings.DailyGoalHours);
        BreakButtonText = _clock.IsBreakActive ? "Cancel break" : "Start break";
        BreakFieldsEnabled = !_clock.IsBreakActive;
        BreakRemainingText = _clock.IsBreakActive
            ? TimeMath.FormatCountdown(TimeMath.CeilSeconds(_clock.BreakRemainingSeconds(now)))
            : "";
        if (IsForceWork)
        {
            CanToggleSession = false;
            ShowResetButton = false;
            BreakFieldsEnabled = false;
        }

        var today = TimeMath.LocalDate(now);
        if (today != _overviewDate)
            SyncOverviewProjects();

        UpdateRing(now, slices);
        if (ShowDashboard)
            SyncDashboard(slices, reshuffle: false);
    }

    void SyncDashboard(IReadOnlyList<WorkSlice> slices, bool reshuffle)
    {
        var today = TimeMath.LocalDate(DateTimeOffset.Now);
        var worked = new Dictionary<string, long>();
        foreach (var slice in slices)
        {
            worked.TryGetValue(slice.ProjectId, out var seconds);
            worked[slice.ProjectId] = seconds + slice.Seconds;
        }

        IReadOnlyDictionary<string, string>? keep = null;
        if (!reshuffle)
            keep = DashboardCards.ToDictionary(card => card.ProjectId, card => card.Phrase);

        var picked = DashboardPhrasePicker.Pick(
            _store.Settings.Projects,
            Random.Shared,
            today,
            worked,
            WorkedYesterday(today),
            keep,
            DateTimeOffset.Now.Hour,
            DashboardPhrasePicker.FirstImportantTitles(_tasks),
            DashboardPhrasePicker.ProjectsWithOpenTasks(_tasks),
            ThresholdSeconds,
            DashboardPhrasePicker.FirstOpenTitles(_tasks));
        if (!reshuffle && SameDashboard(picked))
            return;

        DashboardCards.Clear();
        foreach (var card in picked)
            DashboardCards.Add(card);
        HasDashboardCards = DashboardCards.Count > 0;
    }

    bool SameDashboard(IReadOnlyList<DashboardPhraseCard> next)
    {
        if (next.Count != DashboardCards.Count)
            return false;

        for (var i = 0; i < next.Count; i++)
        {
            var current = DashboardCards[i];
            var card = next[i];
            if (current.ProjectId != card.ProjectId
                || current.Phrase != card.Phrase
                || current.Width != card.Width
                || current.PhraseFontSize != card.PhraseFontSize
                || current.Look != card.Look
                || current.FillHex != card.FillHex
                || current.ForegroundHex != card.ForegroundHex
                || current.ShowPhrase != card.ShowPhrase)
                return false;
        }

        return true;
    }

    IReadOnlySet<string> WorkedYesterday(DateOnly today)
    {
        var yesterday = today.AddDays(-1);
        if (_yesterdayLoaded && _cachedYesterday == yesterday)
            return _workedYesterday;

        _cachedYesterday = yesterday;
        _yesterdayLoaded = true;
        _workedYesterday.Clear();
        foreach (var slice in _store.LoadDay(yesterday).Slices)
        {
            if (slice.Seconds > 0)
                _workedYesterday.Add(slice.ProjectId);
        }

        return _workedYesterday;
    }

    void UpdateRing(DateTimeOffset now, IReadOnlyList<WorkSlice> slices)
    {
        _ = now;
        var settings = _store.Settings;
        ShowRingLabels = ShowDailyOverview;
        var enabled = settings.Projects.Where(project => project.Enabled).ToList();
        var scheduledIds = OverviewProjects.Select(item => item.Id).ToHashSet();
        var includedIds = OverviewProjects.Where(item => item.IncludeInRing).Select(item => item.Id).ToHashSet();
        var included = enabled.Where(project => includedIds.Contains(project.Id)).ToList();
        var chartIds = included.Select(project => project.Id).ToHashSet();
        var overviewSlices = slices.Where(slice => chartIds.Contains(slice.ProjectId)).ToList();
        RingSegments = ShowDailyOverview || SelectedProject is null
            ? DailyRingBuilder.BuildOverview(included, overviewSlices, settings.DailyGoalHours)
            : DailyRingBuilder.BuildSelected(SelectedProject, slices.Where(slice => slice.ProjectId == SelectedProject.Id).Sum(slice => slice.Seconds), settings.DailyGoalHours);

        var disabledIds = settings.Projects.Where(project => !project.Enabled).Select(project => project.Id).ToHashSet();
        var completed = ShowDailyOverview || SelectedProject is null
            ? slices.Where(slice => scheduledIds.Contains(slice.ProjectId) && !disabledIds.Contains(slice.ProjectId)).Sum(slice => slice.Seconds)
            : slices.Where(slice => slice.ProjectId == SelectedProject.Id).Sum(slice => slice.Seconds);
        CompletedText = TimeMath.FormatCompleted(completed);
        OnPropertyChanged(nameof(RingSegments));
    }

    List<WorkSlice> TodaySlices(DateTimeOffset now)
    {
        var today = TimeMath.LocalDate(now);
        var slices = _store.LoadDay(today).Slices.Where(slice => !slice.Open).ToList();
        if (_clock.CurrentOpenSlice(now) is { } open && TimeMath.LocalDate(open.Start) == today)
            slices.Add(open);
        return slices;
    }

    void AlertIfSessionJustCompleted(bool wasComplete)
    {
        if (!_clock.IsSessionComplete)
        {
            _sessionCompleteAlerted = false;
            return;
        }

        if (wasComplete)
            return;

        AlertSessionCompleted();
    }

    void AlertSessionCompleted()
    {
        if (_sessionCompleteAlerted)
            return;

        _sessionCompleteAlerted = true;
        var name = _clock.State.Session?.ProjectName ?? SelectedProject?.Name ?? "";
        _ = PlaySessionCompleteAlertAsync(name);
    }

    async Task PlaySessionCompleteAlertAsync(string projectName)
    {
        try
        {
            await _alarm.PlaySessionCompleteAsync();
        }
        catch
        {
        }

        SessionNotifier.ShowSessionComplete(projectName);
    }

    void StartAlarmIfDue()
    {
        if (!_clock.AlarmDue || _alarmRunning)
            return;

        _alarmRunning = true;
        _ = PlayAlarmAsync();
    }

    async Task PlayAlarmAsync()
    {
        try
        {
            while (_clock.AlarmDue)
            {
                try
                {
                    await _alarm.PlayBeepAsync();
                }
                catch
                {
                    // A missing audio device still consumes the play so the cap holds.
                }

                _clock.MarkAlarmPlayed(DateTimeOffset.Now);
                if (!_clock.AlarmDue)
                    break;
                await Task.Delay(600);
            }
        }
        finally
        {
            _alarmRunning = false;
            Refresh();
        }
    }

    [RelayCommand]
    async Task ChangeBirthDate() => await AskBirthDateAsync();

    async Task AskBirthDateIfMissingAsync()
    {
        if (_store.Settings.DateOfBirth is not null || _birthDatePrompted)
            return;
        _birthDatePrompted = true;
        await AskBirthDateAsync();
    }

    async Task AskBirthDateAsync()
    {
        if (_promptingBirthDate || DialogXamlRoot is null)
            return;

        _promptingBirthDate = true;
        try
        {
            LifeCalendarProfile? picked;
            try
            {
                picked = await DialogService.AskDateOfBirthAsync(
                    DialogXamlRoot,
                    _store.Settings.DateOfBirth,
                    _store.Settings.ExpectedLifeYears);
            }
            catch (Exception ex)
            {
                ErrorText = "Couldn't open the date picker. " + ex.Message;
                return;
            }

            if (picked is null)
                return;

            try
            {
                _store.SetDateOfBirth(picked.Value.DateOfBirth, picked.Value.ExpectedYears);
            }
            catch (Exception ex)
            {
                ErrorText = "Couldn't save your date of birth. " + ex.Message;
                return;
            }

            LoadLifeCalendar();
            if (ShowHistory)
                PublishHistoryYear();
        }
        finally
        {
            _promptingBirthDate = false;
        }
    }

    void LoadLifeCalendar()
    {
        OnPropertyChanged(nameof(HasBirthDate));
        var birthDate = _store.Settings.DateOfBirth;
        if (birthDate is null)
        {
            LifeCalendar = null;
            LifeCalendarSummaryText = "Add your date of birth to draw your life calendar.";
            LifeCalendarProgressText = "";
            LifeCalendarLegendText = "";
            return;
        }

        var calendar = LifeCalendarBuilder.Build(
            birthDate.Value,
            TimeMath.LocalDate(DateTimeOffset.Now),
            _store.Settings.ExpectedLifeYears);
        LifeCalendar = calendar;
        LifeCalendarSummaryText = string.Format(
            CultureInfo.CurrentCulture,
            "{0} years old · born {1:d MMMM yyyy} · expecting {2} years",
            calendar.AgeYears,
            birthDate.Value,
            calendar.ExpectedYears);
        LifeCalendarProgressText = string.Format(
            CultureInfo.CurrentCulture,
            "{0:N0} of {1:N0} lived ({2:P0}) · {3:N0} ahead",
            calendar.DotsLived,
            calendar.TotalDots,
            calendar.PercentLived,
            calendar.DotsAhead);
        LifeCalendarLegendText = string.Format(
            CultureInfo.CurrentCulture,
            "Each square is 1/48 of a year · groups of 12 · a gap every 5 years · {0} years",
            calendar.ExpectedYears);
    }

    void RefreshLifeCalendarLive(DateTimeOffset now)
    {
        if (!ShowLifeCalendar || _store.Settings.DateOfBirth is null)
            return;
        if (LifeCalendar is { } calendar && calendar.Today == TimeMath.LocalDate(now))
            return;
        LoadLifeCalendar();
    }

    void StartLoadHistory()
    {
        var version = ++_historyLoad;
        var now = DateTimeOffset.Now;
        var keep = SelectedHistoryDay?.Date;
        var accuracy = Math.Max(0, _store.Settings.ReasonThresholdMinutes) * 60;
        var goal = _store.Settings.DailyGoalHours;
        var count = _store.CountDays();
        if (_historyLogsLoaded && count == _historyLogCount)
        {
            _historyAccuracySeconds = accuracy;
            _historyFallbackGoal = goal;
            _historyLogs = CollectLogs(now);
            ApplyLoadedHistory(version, now, keep);
            return;
        }

        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        Task.Run(() =>
        {
            Dictionary<DateOnly, HistoryDayLog> logs;
            try
            {
                logs = _store.ReadHistoryLogs(goal);
                var today = TimeMath.LocalDate(now);
                if (_store.DayExists(today))
                    logs[today] = ReadLog(today, now, goal);
            }
            catch
            {
                logs = [];
            }

            dispatcher?.TryEnqueue(() =>
            {
                if (version != _historyLoad || !ShowHistory)
                    return;

                _historyAccuracySeconds = accuracy;
                _historyFallbackGoal = goal;
                _historyLogs = logs;
                _historyLogsLoaded = true;
                _historyLogCount = count;
                RememberLoggedDays(logs);
                ApplyLoadedHistory(version, now, keep);
            });
        });
    }

    void ApplyLoadedHistory(int version, DateTimeOffset now, DateOnly? keep)
    {
        if (version != _historyLoad || !ShowHistory)
            return;

        var today = TimeMath.LocalDate(now);
        _historyToday = today;
        _historyYears = HistoryCalendarBuilder.AvailableYears(_historyLogs.Keys, today.Year).ToList();
        var anchor = keep ?? today;
        if (_displayedHistoryYear == 0 || !_historyYears.Contains(_displayedHistoryYear))
            _displayedHistoryYear = HistoryCalendarBuilder.DisplayYear(_historyYears, anchor);

        _suppress++;
        try
        {
            ShowHistoryWeek = false;
            SelectedHistoryDay = new HistoryDayItem(anchor);
            PublishHistoryYear();
        }
        finally
        {
            _suppress--;
        }

        LoadTimeline();
    }

    [RelayCommand]
    void ShowPreviousHistoryYear() => ShowHistoryYear(-1);

    [RelayCommand]
    void ShowNextHistoryYear() => ShowHistoryYear(1);

    [RelayCommand]
    void SelectHistoryDate(DateOnly date)
    {
        if (date == default)
            return;

        ShowHistoryWeek = false;
        MarkHistorySelection(date, week: false);
        if (SelectedHistoryDay?.Date == date)
            LoadTimeline();
        else
            SelectedHistoryDay = new HistoryDayItem(date);
        BumpHistory();
    }

    [RelayCommand]
    void SelectHistoryWeek(DateOnly date)
    {
        if (date == default)
            return;

        var start = HistoryCalendarBuilder.WeekStart(date);
        ShowHistoryWeek = true;
        MarkHistorySelection(start, week: true);
        if (SelectedHistoryDay?.Date == start)
            LoadWeekSummary();
        else
            SelectedHistoryDay = new HistoryDayItem(start);
        BumpHistory();
    }

    void MarkHistorySelection(DateOnly? date, bool week)
    {
        if (HistoryYear is null)
            return;

        var start = date is DateOnly day ? HistoryCalendarBuilder.WeekStart(day) : (DateOnly?)null;
        foreach (var item in HistoryYear.Weeks)
        {
            item.IsSelected = week && item.Start == start;
            foreach (var tile in item.Days)
                tile.IsSelected = !week && tile.Date == date;
        }
    }

    void ShowHistoryYear(int delta)
    {
        var year = HistoryCalendarBuilder.Step(_historyYears, _displayedHistoryYear, delta);
        if (year == _displayedHistoryYear)
            return;

        _displayedHistoryYear = year;
        PublishHistoryYear();
    }

    void PublishHistoryYear()
    {
        var calendar = HistoryCalendarBuilder.Build(
            _displayedHistoryYear,
            _historyToday == default ? TimeMath.LocalDate(DateTimeOffset.Now) : _historyToday,
            SelectedHistoryDay?.Date,
            _historyLogs,
            _historyAccuracySeconds,
            _historyFallbackGoal,
            _historyYears,
            CultureInfo.CurrentCulture,
            _store.Settings.DateOfBirth);

        HistoryYear = calendar;
        MarkHistorySelection(SelectedHistoryDay?.Date, ShowHistoryWeek);
        OnPropertyChanged(nameof(HistoryYear));
        OnPropertyChanged(nameof(HistoryScrollDate));
        BumpHistory();
        HistoryYearText = _displayedHistoryYear.ToString(CultureInfo.CurrentCulture);
        CanGoToPreviousHistoryYear = calendar.CanGoPrevious;
        CanGoToNextHistoryYear = calendar.CanGoNext;
    }

    Dictionary<DateOnly, HistoryDayLog> CollectLogs(DateTimeOffset now)
    {
        var today = TimeMath.LocalDate(now);
        var count = _store.CountDays();
        if (_historyLogsLoaded && count == _historyLogCount)
        {
            if (_store.DayExists(today))
                _historyLogs[today] = ReadLog(today, now);
            else
                _historyLogs.Remove(today);
            RememberLoggedDays(_historyLogs);
            return _historyLogs;
        }

        var logs = _store.ReadHistoryLogs(_historyFallbackGoal);
        if (_store.DayExists(today))
            logs[today] = ReadLog(today, now);
        _historyLogsLoaded = true;
        _historyLogCount = count;
        RememberLoggedDays(logs);
        return logs;
    }

    void RememberLoggedDays(Dictionary<DateOnly, HistoryDayLog> logs)
    {
        _loggedHistoryDays.Clear();
        foreach (var date in logs.Keys)
            _loggedHistoryDays.Add(date);
    }

    HistoryDayLog ReadLog(DateOnly date, DateTimeOffset now)
        => ReadLog(date, now, _historyFallbackGoal);

    HistoryDayLog ReadLog(DateOnly date, DateTimeOffset now, double fallbackGoal)
    {
        var day = _store.LoadDay(date);
        var goal = day.Totals.DailyGoalHours > 0 ? day.Totals.DailyGoalHours : fallbackGoal;
        var hasActivity = day.Slices.Count > 0 || day.Stops.Count > 0 || day.Breaks.Count > 0;
        return new HistoryDayLog(HistoryCalendarBuilder.WorkedSeconds(day, now), goal, hasActivity);
    }

    IEnumerable<HistoryCalendarDay> EnumerateHistoryDays()
        => HistoryYear?.Weeks.SelectMany(week => week.Days) ?? [];

    void BumpHistory()
    {
        HistoryRevision++;
        OnPropertyChanged(nameof(HistoryRevision));
    }

    void RefreshHistoryLive(DateTimeOffset now)
    {
        if (!ShowHistory)
            return;

        var today = TimeMath.LocalDate(now);
        if (today != _historyToday)
        {
            StartLoadHistory();
            return;
        }

        HistoryDayLog? log = null;
        if (_store.DayExists(today))
        {
            log = ReadLog(today, now);
            _historyLogs[today] = log.Value;
            if (_loggedHistoryDays.Add(today))
            {
                _historyLogCount = _store.CountDays();
                var years = HistoryCalendarBuilder.AvailableYears(_loggedHistoryDays, today.Year);
                if (!years.SequenceEqual(_historyYears))
                {
                    _historyYears = years.ToList();
                    var index = _historyYears.IndexOf(_displayedHistoryYear);
                    CanGoToPreviousHistoryYear = index > 0;
                    CanGoToNextHistoryYear = index >= 0 && index < _historyYears.Count - 1;
                }
            }
        }

        var changed = false;
        foreach (var tile in EnumerateHistoryDays())
        {
            if (tile.Date == today)
            {
                changed |= tile.SetAppearance(
                    today,
                    log,
                    _historyAccuracySeconds,
                    _historyFallbackGoal,
                    ShowHistoryWeek ? null : SelectedHistoryDay?.Date,
                    CultureInfo.CurrentCulture);
            }
        }

        if (changed)
            BumpHistory();

        if (SelectedHistoryDay is not { } selected)
            return;

        if (!ShowHistoryWeek)
        {
            if (selected.Date != today || !_store.DayExists(today))
                return;

            var day = _store.LoadDay(today);
            var dayStamp = HistoryTimelineBuilder.Stamp(day);
            if (dayStamp != _historyStamp)
            {
                LoadTimeline();
                return;
            }

            foreach (var ev in HistoryEvents.Where(item => item.Open))
            {
                if (ev.Kind == HistoryEventKind.Work)
                {
                    var slice = day.Slices.FirstOrDefault(item => item.Open && item.Start == ev.Start);
                    if (slice is null)
                        continue;
                    var seconds = slice.Seconds > 0 ? slice.Seconds : TimeMath.SecondsBetween(slice.Start, now);
                    HistoryTimelineBuilder.RefreshTiming(ev, null, seconds, true);
                }
                else
                {
                    var stop = day.Stops.FirstOrDefault(item => item.Open && item.Start == ev.Start);
                    if (stop is not null)
                    {
                        var seconds = stop.Seconds > 0 ? stop.Seconds : TimeMath.SecondsBetween(stop.Start, now);
                        HistoryTimelineBuilder.RefreshTiming(ev, null, seconds, true);
                        continue;
                    }

                    var entry = day.Breaks.FirstOrDefault(item => item.Open && item.Start == ev.Start);
                    if (entry is null)
                        continue;
                    HistoryTimelineBuilder.RefreshTiming(ev, null, TimeMath.SecondsBetween(entry.Start, now), true);
                }
            }

            HistorySummaryText = HistoryTimelineBuilder.Build(day, now).SummaryText;
            BindHistoryRings(day);
            SyncHistoryStops();
            return;
        }

        var start = HistoryCalendarBuilder.WeekStart(selected.Date);
        if (today < start || today > start.AddDays(6))
            return;

        var todayFile = _store.DayExists(today) ? _store.LoadDay(today) : null;
        var stamp = todayFile is null ? "" : HistoryTimelineBuilder.Stamp(todayFile);
        var live = todayFile?.Slices.Any(slice => slice.Open) == true
            || todayFile?.Stops.Any(stop => stop.Open) == true
            || todayFile?.Breaks.Any(entry => entry.Open) == true;
        if (stamp != _historyStamp || live)
            LoadWeekSummary();
    }

    void LoadTimeline()
    {
        HistoryEvents.Clear();
        NotLoggedEvents.Clear();
        HasNotLoggedEvents = false;
        HistoryProjects.Clear();
        HistoryStops.Clear();
        HistoryBarItems = [];
        HistoryOverviewSegments = [];
        _historyStamp = "";
        OnPropertyChanged(nameof(HasSelectedHistoryDay));
        OnPropertyChanged(nameof(ShowHistoryDay));

        if (SelectedHistoryDay is null || ShowHistoryWeek)
        {
            if (SelectedHistoryDay is null)
            {
                HistoryDateText = "History";
                HistorySummaryText = "Select a day to see its log.";
            }

            HasHistoryEvents = false;
            HasHistoryStops = false;
            HistoryOverviewProjects.Clear();
            HistoryGoalHoursNumber = TimeMath.FormatGoalNumber(_store.Settings.DailyGoalHours);
            OnPropertyChanged(nameof(HistoryBarItems));
            OnPropertyChanged(nameof(HistoryOverviewSegments));
            return;
        }

        var now = DateTimeOffset.Now;
        var day = _store.LoadDay(SelectedHistoryDay.Date);
        var view = HistoryTimelineBuilder.Build(day, now);
        HistoryDateText = view.DateText;
        HistorySummaryText = view.SummaryText;
        foreach (var item in view.Events)
            HistoryEvents.Add(item);
        SyncNotLogged();
        foreach (var project in view.Projects)
            HistoryProjects.Add(project);
        HistoryBarItems = view.BarSegments;
        HasHistoryEvents = HistoryEvents.Count > 0;
        _historyStamp = HistoryTimelineBuilder.Stamp(day);
        SyncHistoryStops();
        SyncHistoryOverviewProjects(day);
        BindHistoryRings(day);
        OnPropertyChanged(nameof(HistoryBarItems));
    }

    void LoadWeekSummary()
    {
        HistoryProjects.Clear();
        OnPropertyChanged(nameof(HasSelectedHistoryDay));

        if (SelectedHistoryDay is null)
        {
            HistoryDateText = "History";
            HistorySummaryText = "Select a week to see its summary.";
            HistoryWeekGoalLabel = WeekGoalLabel(0, _store.Settings.WeeklyGoalHours);
            HistoryWeekGoalSeconds = (long)Math.Round(_store.Settings.WeeklyGoalHours * 3600d, MidpointRounding.AwayFromZero);
            HistoryWeekShares = [];
            HistoryStops.Clear();
            HasHistoryStops = false;
            _historyStamp = "";
            OnPropertyChanged(nameof(HistoryWeekGoalSeconds));
            OnPropertyChanged(nameof(HistoryWeekShares));
            return;
        }

        var now = DateTimeOffset.Now;
        var start = HistoryCalendarBuilder.WeekStart(SelectedHistoryDay.Date);
        var days = new List<DayFile>(7);
        for (var offset = 0; offset < 7; offset++)
            days.Add(_store.LoadDay(start.AddDays(offset)));

        var summary = HistoryWeekSummaryBuilder.Build(
            start,
            days,
            _store.Settings.WeeklyGoalHours,
            now,
            _store.Settings.DateOfBirth,
            CultureInfo.CurrentCulture);
        HistoryDateText = summary.Title;
        HistorySummaryText = summary.WorkText;
        HistoryWeekGoalLabel = WeekGoalLabel(summary.WorkSeconds, _store.Settings.WeeklyGoalHours);
        HistoryWeekGoalSeconds = summary.GoalSeconds;
        HistoryWeekShares = summary.Shares;
        foreach (var project in summary.Projects)
            HistoryProjects.Add(project);

        var weekEvents = days.SelectMany(day => HistoryTimelineBuilder.Build(day, now).Events);
        SyncHistoryStops(weekEvents);

        var today = TimeMath.LocalDate(now);
        _historyStamp = today >= start && today <= start.AddDays(6) && _store.DayExists(today)
            ? HistoryTimelineBuilder.Stamp(_store.LoadDay(today))
            : "";
        OnPropertyChanged(nameof(HistoryWeekGoalSeconds));
        OnPropertyChanged(nameof(HistoryWeekShares));
    }

    static string WeekGoalLabel(long workSeconds, double goalHours)
        => string.Format(
            CultureInfo.CurrentCulture,
            "{0}/{1} hours",
            TimeMath.FormatGoalNumber(workSeconds / 3600d),
            TimeMath.FormatGoalNumber(goalHours));

    void SyncHistoryStops(IEnumerable<HistoryEvent>? events = null)
    {
        var next = HistoryTimelineBuilder.BuildStopTotals(events ?? HistoryEvents);
        var incoming = next.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);
        for (var i = HistoryStops.Count - 1; i >= 0; i--)
        {
            if (!incoming.Contains(HistoryStops[i].Key))
                HistoryStops.RemoveAt(i);
        }

        var byKey = HistoryStops.ToDictionary(item => item.Key, StringComparer.Ordinal);
        foreach (var item in next)
        {
            if (!byKey.TryGetValue(item.Key, out var current))
            {
                HistoryStops.Add(item);
                continue;
            }

            current.Seconds = item.Seconds;
            current.DurationText = item.DurationText;
            current.Share = item.Share;
            current.Detail = item.Detail;
            current.HasDetail = item.HasDetail;
            current.Count = item.Count;
            current.Open = item.Open;
        }

        for (var target = 0; target < next.Count; target++)
        {
            var index = -1;
            for (var i = 0; i < HistoryStops.Count; i++)
            {
                if (HistoryStops[i].Key == next[target].Key)
                {
                    index = i;
                    break;
                }
            }

            if (index >= 0 && index != target)
                HistoryStops.Move(index, target);
        }

        HasHistoryStops = HistoryStops.Count > 0;
    }

    void SyncNotLogged()
    {
        NotLoggedEvents.Clear();
        foreach (var item in HistoryEvents.Where(item => TimeStore.IsNotLoggedReason(item.Reason)))
            NotLoggedEvents.Add(item);
        HasNotLoggedEvents = NotLoggedEvents.Count > 0;
    }

    void RefreshHistoryAfterLogChange()
    {
        var now = DateTimeOffset.Now;
        var today = TimeMath.LocalDate(now);
        if (_historyLogsLoaded && _store.DayExists(today))
            _historyLogs[today] = ReadLog(today, now);
        BumpHistory();
        if (!ShowHistory)
            return;
        if (ShowHistoryWeek)
            LoadWeekSummary();
        else if (SelectedHistoryDay is not null)
            LoadTimeline();
    }

    [RelayCommand]
    async Task EditHistoryPause(HistoryEvent? item)
    {
        if (item is not { CanEdit: true, End: DateTimeOffset end } || DialogXamlRoot is null || _promptingReason)
            return;
        if (SelectedHistoryDay is null)
            return;

        _promptingReason = true;
        try
        {
            var seconds = TimeMath.SecondsBetween(item.Start, end);
            var projects = _store.Settings.Projects.Where(project => project.Enabled).ToList();
            Project? initialProject = null;
            string? initialReason = item.HasReason ? item.Reason : null;
            if (item.Kind == HistoryEventKind.Work)
            {
                initialReason = null;
                initialProject = _store.Settings.FindProject(item.ProjectId)
                    ?? new Project { Id = item.ProjectId, Name = item.Title, Color = item.Color };
                if (projects.All(project => project.Id != initialProject.Id))
                    projects.Insert(0, initialProject);
            }

            var reason = await DialogService.AskReasonAsync(
                DialogXamlRoot,
                endingSession: false,
                item.Start,
                seconds,
                _store.ListBreakReasons(),
                projects,
                forgetReason: ForgetSavedBreakReason,
                continueAt: end,
                initialReason: initialReason,
                initialProject: initialProject);
            if (reason is null || reason.Parts.Count == 0)
                return;

            var remembered = false;
            foreach (var text in ReasonsToRemember(reason))
            {
                _store.RememberBreakReason(text);
                remembered = true;
            }

            if (remembered)
                ReloadBreakReasons();

            var date = SelectedHistoryDay.Date;
            var day = _store.LoadDay(date);
            if (!PauseHistoryEdit.TryApply(day, item.Kind, item.ProjectId, item.Start, end, reason.Parts))
            {
                await DialogService.ShowErrorAsync(DialogXamlRoot, "That entry is no longer in this day's log.");
                return;
            }

            _store.SaveDay(day);
            if (_historyLogsLoaded)
                _historyLogs[date] = ReadLog(date, DateTimeOffset.Now);
            BumpHistory();
            LoadTimeline();
            var today = TimeMath.LocalDate(DateTimeOffset.Now);
            if (date == today.AddDays(-1))
                _yesterdayLoaded = false;
            if (date == today || ShowDashboard)
                Refresh();
        }
        finally
        {
            _promptingReason = false;
        }
    }

    [RelayCommand]
    void RemoveSavedBreakReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || TimeStore.IsPresetBreakReason(reason))
            return;

        var typed = BreakReason;
        ForgetSavedBreakReason(reason);
        if (string.Equals(typed, reason.Trim(), StringComparison.OrdinalIgnoreCase))
            BreakReason = typed;
    }

    void ForgetSavedBreakReason(string reason)
    {
        _store.ForgetBreakReason(reason);
        ReloadBreakReasons();
    }

    void ReloadBreakReasons()
    {
        SavedBreakReasons.Clear();
        SavedBreakReasons.Add(SavedReasonItem.Preset(TimeStore.LongBreakReason));
        SavedBreakReasons.Add(SavedReasonItem.Preset(TimeStore.ShortBreakReason));
        foreach (var reason in _store.ListBreakReasons())
            SavedBreakReasons.Add(SavedReasonItem.Custom(reason));
    }

    void SyncOverviewProjects()
    {
        var now = DateTimeOffset.Now;
        var today = TimeMath.LocalDate(now);
        _overviewDate = today;
        var yesterday = WorkedYesterday(today);
        var visible = OverviewProjects.ToDictionary(item => item.Id, item => item.IncludeInRing);
        OverviewProjects.Clear();
        foreach (var project in ActiveOn(today, yesterday))
            OverviewProjects.Add(new OverviewProjectItem(project, visible.GetValueOrDefault(project.Id, true), ApplyOverviewProjectFilter));
    }

    List<Project> ActiveOn(DateOnly date, IReadOnlySet<string> workedYesterday)
    {
        return _store.Settings.Projects
            .Where(project => project.Enabled && ProjectSchedule.IsScheduled(project, date, workedYesterday.Contains(project.Id)))
            .ToList();
    }

    void ApplyOverviewProjectFilter()
    {
        if (_suppress > 0)
            return;
        UpdateRing(DateTimeOffset.Now, TodaySlices(DateTimeOffset.Now));
    }

    void SyncHistoryOverviewProjects(DayFile day)
    {
        var visible = HistoryOverviewProjects.ToDictionary(item => item.Id, item => item.IncludeInRing);
        HistoryOverviewProjects.Clear();
        foreach (var project in HistoryRingProjects(day))
            HistoryOverviewProjects.Add(new OverviewProjectItem(project, visible.GetValueOrDefault(project.Id, true), ApplyHistoryOverviewFilter));
    }

    void ApplyHistoryOverviewFilter()
    {
        if (_suppress > 0 || SelectedHistoryDay is null)
            return;
        BindHistoryRings(_store.LoadDay(SelectedHistoryDay.Date));
    }

    void BindHistoryRings(DayFile day)
    {
        var projects = HistoryRingProjects(day);
        var dailyGoal = day.Totals.DailyGoalHours > 0 ? day.Totals.DailyGoalHours : _store.Settings.DailyGoalHours;
        var includedIds = HistoryOverviewProjects.Where(item => item.IncludeInRing).Select(item => item.Id).ToHashSet();
        var included = projects.Where(project => includedIds.Contains(project.Id)).ToList();
        var chartIds = included.Select(project => project.Id).ToHashSet();
        var slices = day.Slices.Where(slice => chartIds.Contains(slice.ProjectId)).ToList();
        HistoryOverviewSegments = DailyRingBuilder.BuildOverview(included, slices, dailyGoal);
        HistoryGoalHoursNumber = TimeMath.FormatGoalNumber(dailyGoal);
        OnPropertyChanged(nameof(HistoryOverviewSegments));
    }

    List<Project> HistoryRingProjects(DayFile day)
    {
        var today = TimeMath.LocalDate(DateTimeOffset.Now);
        if (DateOnly.TryParse(day.Date, out var date) && date == today)
            return ActiveOn(today, WorkedYesterday(today));

        return HistoryRingFilter.AboveAccuracy(
            day.Slices,
            _store.Settings.Projects,
            day.Totals.ProjectGoals ?? [],
            ThresholdSeconds);
    }

    void LoadJournalPage()
    {
        FlushJournal();
        _journalToday = TimeMath.LocalDate(DateTimeOffset.Now);
        var saved = _store.ListJournals();
        JournalEntries.Clear();
        var today = saved.FirstOrDefault(entry => entry.Date == _journalToday && entry.HasWriting);
        JournalEntries.Add(new JournalListItem(_journalToday, pinnedToday: true) { Title = today?.Title ?? "" });
        foreach (var entry in saved)
        {
            if (!entry.HasWriting || entry.Date == _journalToday)
                continue;
            JournalEntries.Add(new JournalListItem(entry.Date) { Title = entry.Title });
        }

        if (_journalDate == default)
            _journalDate = _journalToday;
        ReadJournal(_journalDate);
        SelectJournalItem(_journalDate);
    }

    void OpenJournal(DateOnly date)
    {
        if (date == _journalDate)
            return;

        FlushJournal();
        ReadJournal(date);
        SelectJournalItem(date);
    }

    void ReadJournal(DateOnly date)
    {
        _journalLoad++;
        try
        {
            _journalDate = date;
            var entry = _store.HasDataFolder ? _store.LoadJournal(date) : new JournalEntry(date, "", "");
            _savedJournalTitle = entry.Title;
            _savedJournalBody = entry.Body;
            _journalDirty = false;
            JournalTitle = entry.Title;
            JournalBody = entry.Body;
        }
        finally
        {
            _journalLoad--;
        }
    }

    void NoteJournalEdit()
    {
        if (_journalLoad > 0 || _journalDate == default)
            return;

        _journalDirty = JournalTitle != _savedJournalTitle || JournalBody != _savedJournalBody;
        var writing = JournalText.HasWriting(JournalTitle, JournalBody);
        var item = FindJournalItem(_journalDate);
        if (writing)
        {
            if (item is null)
            {
                item = new JournalListItem(_journalDate) { Title = JournalTitle };
                var index = JournalEntries.Count > 0 && JournalEntries[0].IsPinnedToday ? 1 : 0;
                while (index < JournalEntries.Count && JournalEntries[index].Date > _journalDate)
                    index++;
                JournalEntries.Insert(index, item);
                SelectJournalItem(_journalDate);
            }
            else
                item.Title = JournalTitle;
        }
        else if (item is not null)
        {
            if (item.IsPinnedToday)
                item.Title = "";
            else
            {
                JournalEntries.Remove(item);
                if (ReferenceEquals(SelectedJournalEntry, item))
                {
                    _journalLoad++;
                    try
                    {
                        SelectedJournalEntry = null;
                    }
                    finally
                    {
                        _journalLoad--;
                    }
                }
            }
        }

        if (_journalDirty)
            ScheduleJournalSave();
        else
            _journalSaveTimer?.Stop();
    }

    void ScheduleJournalSave()
    {
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (queue is null)
        {
            FlushJournal();
            return;
        }

        _journalSaveTimer ??= queue.CreateTimer();
        _journalSaveTimer.Interval = TimeSpan.FromMilliseconds(400);
        _journalSaveTimer.IsRepeating = false;
        _journalSaveTimer.Tick -= OnJournalSaveTick;
        _journalSaveTimer.Tick += OnJournalSaveTick;
        _journalSaveTimer.Start();
    }

    void OnJournalSaveTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        _ = sender;
        _ = args;
        FlushJournal();
    }

    public void FlushJournal()
    {
        _journalSaveTimer?.Stop();
        if (!_journalDirty || _journalDate == default || !_store.HasDataFolder)
            return;

        _store.SaveJournal(_journalDate, JournalTitle, JournalBody);
        _savedJournalTitle = JournalTitle;
        _savedJournalBody = JournalBody;
        _journalDirty = false;
    }

    JournalListItem? FindJournalItem(DateOnly date)
    {
        if (date == _journalToday)
            return JournalEntries.FirstOrDefault(item => item.IsPinnedToday);
        return JournalEntries.FirstOrDefault(item => !item.IsPinnedToday && item.Date == date);
    }

    void SelectJournalItem(DateOnly date)
    {
        var item = FindJournalItem(date);
        if (ReferenceEquals(SelectedJournalEntry, item))
            return;

        _journalLoad++;
        try
        {
            SelectedJournalEntry = item;
        }
        finally
        {
            _journalLoad--;
        }
    }

    bool IsLive => _clock.State.Session is not null || _clock.State.Break is not null;

    int ThresholdSeconds => _store.Settings.ReasonThresholdMinutes * 60;

    int SessionSeconds(Project? project)
    {
        var minutes = project?.SessionLengthMinutes > 0
            ? project.SessionLengthMinutes
            : _store.Settings.SessionLengthMinutes;
        return Math.Max(1, minutes) * 60;
    }
}

public sealed class SavedReasonItem
{
    public string Text { get; init; } = "";
    public bool CanDelete { get; init; }
    public bool ShowBreakBadge { get; init; }
    public string BadgeColor { get; init; } = HistoryTimelineBuilder.BreakColor;

    public override string ToString() => Text;

    public static SavedReasonItem Preset(string text) => new()
    {
        Text = text,
        CanDelete = false,
        ShowBreakBadge = true
    };

    public static SavedReasonItem Custom(string text) => new()
    {
        Text = text,
        CanDelete = true
    };
}

public partial class OverviewProjectItem : ObservableObject
{
    readonly Action _changed;
    bool _ready;

    public OverviewProjectItem(Project project, bool includeInRing, Action changed)
    {
        Id = project.Id;
        Name = project.Name;
        Color = project.Color;
        _changed = changed;
        IncludeInRing = includeInRing;
        _ready = true;
    }

    public string Id { get; }
    public string Name { get; }
    public string Color { get; }

    [ObservableProperty]
    public partial bool IncludeInRing { get; set; }

    partial void OnIncludeInRingChanged(bool value)
    {
        if (_ready)
            _changed();
    }
}