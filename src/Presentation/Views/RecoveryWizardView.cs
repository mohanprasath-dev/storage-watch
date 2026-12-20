using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Flagship 6-step guided storage recovery workflow ("Help me free up space").
// Always honest about measurements, never double-counts nested folders,
// strictly isolates Demo Mode from real files, and delegates real recycling through Policy.Request.
internal sealed class RecoveryWizardView : Grid
{
	private enum FocusMode
	{
		LargestItems,
		RecentlyGrowing,
		DeveloperFiles,
		DuplicateFiles,
		AppManaged
	}

	private enum FindingCategory
	{
		GeneratedProjectFiles,
		LargePersonalFolders,
		DuplicateFiles,
		AppManagedStorage,
		ProtectedOrUnknown
	}

	private sealed class FocusOption
	{
		internal FocusMode Mode;
		internal string Title;
		internal string Description;
		internal string ScanModeLabel;
		internal string IconName;
		internal string BadgeTone;
	}

	private sealed class FindingItem
	{
		internal string Name;
		internal string FullPath;
		internal string DriveRoot;
		internal string PolicyKind;
		internal string Ecosystem;
		internal string ClassificationLabel;
		internal string RiskTone;
		internal string WhyExists;
		internal string RemovalImpact;
		internal string RecoveryRequirements;
		internal string OfficialHint;
		internal string WarningNote;
		internal string IneligibleReason;
		internal long SizeBytes;
		internal long DeltaBytes;
		internal bool HasDelta;
		internal int ItemCount;
		internal bool RequiresInternet;
		internal bool IsEligibleCandidate;
		internal bool IsHardLinkOnly;
		internal bool IsDirectory;
		internal bool IsProtected;
		internal FindingCategory Category;
	}

	private sealed class ActionResultState
	{
		internal bool HasAttempted;
		internal bool WasSimulated;
		internal bool WasCancelled;
		internal bool WasBlocked;
		internal bool Succeeded;
		internal string Headline;
		internal string Explanation;
		internal string AffectedPath;
		internal string RestoreGuidance;
		internal string MeasuredFreeSpaceText;
		internal string StatusTone;
	}

	private static readonly string[] StepLabels = new string[]
	{
		"1. Location",
		"2. Focus",
		"3. Scan",
		"4. Findings",
		"5. Review",
		"6. Done"
	};

	private static readonly FocusOption[] FocusOptions = new FocusOption[]
	{
		new FocusOption
		{
			Mode = FocusMode.LargestItems,
			Title = "Largest files and folders",
			Description = "Fast metadata scan — finds heavy folders quickly.",
			ScanModeLabel = "Fast",
			IconName = "hard-drive",
			BadgeTone = "blue"
		},
		new FocusOption
		{
			Mode = FocusMode.RecentlyGrowing,
			Title = "Recently growing folders",
			Description = "Compares against your previous scan. From your saved scan snapshot.",
			ScanModeLabel = "Saved snapshot",
			IconName = "trending-up",
			BadgeTone = "lavender"
		},
		new FocusOption
		{
			Mode = FocusMode.DeveloperFiles,
			Title = "Developer build files",
			Description = "Finds node_modules, target, .venv, .next, and caches. From your saved scan snapshot.",
			ScanModeLabel = "Saved snapshot",
			IconName = "code-2",
			BadgeTone = "sage"
		},
		new FocusOption
		{
			Mode = FocusMode.DuplicateFiles,
			Title = "Duplicate files",
			Description = "Reads file contents — opt-in, takes longer.",
			ScanModeLabel = "Content hash",
			IconName = "copy",
			BadgeTone = "yellow"
		},
		new FocusOption
		{
			Mode = FocusMode.AppManaged,
			Title = "Application-managed storage",
			Description = "Inspects Docker, WSL, and system-managed space. From your saved scan snapshot.",
			ScanModeLabel = "Saved snapshot",
			IconName = "layers",
			BadgeTone = "neutral"
		}
	};

	private readonly TextBlock _headerSubtitle;
	private readonly Border _demoBadge;
	private readonly Border _stepperHost;
	private readonly ScrollViewer _scrollViewer;
	private readonly ContentControl _stepHost;
	private readonly Button _backBtn;
	private readonly Button _nextBtn;
	private readonly TextBlock _footerHint;

	private Settings _settings;
	private List<DriveMetric> _drives = new List<DriveMetric>();
	private ReportDataset _report;
	private Window _owner;
	private bool _isDemoMode;
	private int _currentStep;

	private string _selectedDriveRoot = string.Empty;
	private string _customFolderPath = string.Empty;
	private FocusMode _selectedFocus = FocusMode.LargestItems;

	private List<FindingItem> _findings = new List<FindingItem>();
	private FindingItem _selectedItem;
	private ActionResultState _actionResult;

	private sealed class ScanRunState
	{
		internal CancellationTokenSource Cts;
		internal Stopwatch Stopwatch;
		internal long ItemsExamined;
		internal string CurrentOperation = "Preparing analysis...";
		internal int DemoTickCount;
		internal volatile bool Cancelled;
	}

	private ScanRunState _activeRun;
	private DispatcherTimer _progressTimer;
	private bool _isScanning;
	private long _lastItemsExamined;
	private string _lastOperation = "Preparing analysis...";
	private TimeSpan _lastElapsed = TimeSpan.Zero;
	private string _scanError = string.Empty;

	// Live controls on Step 3 (Analyze)
	private TextBlock _scanOpText;
	private TextBlock _scanCountText;
	private TextBlock _scanElapsedText;
	private Border _scanCapsule;
	private TranslateTransform _scanCapsuleTransform;
	private Border _scanTrack;

	internal event Action Closed;
	internal event Action<string> AnalyzeFolderRequested;
	internal event Action<string> NavigateRequested;
	internal event Action<string, string> ToastRequested;
	internal event Action CleanupCompleted;

	internal bool IsDemoMode
	{
		get { return _isDemoMode; }
	}

	internal int CurrentStep
	{
		get { return _currentStep; }
	}

	internal RecoveryWizardView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Header
		Grid header = new Grid();
		header.Margin = new Thickness(0, 0, 0, 14);
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel headLeft = new StackPanel();
		TextBlock title = UiKit.MakeText("Help me free up space", 28, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		headLeft.Children.Add(title);

		_headerSubtitle = UiKit.MakeText(
			"A calm, step-by-step guide to understanding what is using space before you change anything.",
			13,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		_headerSubtitle.TextWrapping = TextWrapping.Wrap;
		_headerSubtitle.Margin = new Thickness(0, 4, 0, 0);
		headLeft.Children.Add(_headerSubtitle);
		SetColumn(headLeft, 0);
		header.Children.Add(headLeft);

		StackPanel headRight = new StackPanel();
		headRight.Orientation = Orientation.Horizontal;
		headRight.VerticalAlignment = VerticalAlignment.Center;
		headRight.Margin = new Thickness(16, 0, 0, 0);

		_demoBadge = UiKit.MakeStatusBadge("Demo Mode — simulated data", "yellow");
		_demoBadge.Margin = new Thickness(0, 0, 10, 0);
		_demoBadge.Visibility = Visibility.Collapsed;
		headRight.Children.Add(_demoBadge);

		Button closeBtn = UiKit.MakeGhostButton("Close", "x", delegate
		{
			CancelActiveWork();
			RaiseClosed();
		});
		closeBtn.ToolTip = "Close guided recovery";
		headRight.Children.Add(closeBtn);
		SetColumn(headRight, 1);
		header.Children.Add(headRight);

		SetRow(header, 0);
		Children.Add(header);

		// Stepper bar
		_stepperHost = new Border();
		_stepperHost.CornerRadius = DesignTokens.RadiusPanel;
		_stepperHost.BorderThickness = new Thickness(1);
		_stepperHost.Padding = new Thickness(14, 10, 14, 10);
		_stepperHost.Margin = new Thickness(0, 0, 0, 18);
		_stepperHost.SnapsToDevicePixels = true;
		_stepperHost.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		_stepperHost.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		SetRow(_stepperHost, 1);
		Children.Add(_stepperHost);

		// Main scrollable step host
		_scrollViewer = new ScrollViewer();
		_scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		_scrollViewer.Padding = new Thickness(0, 0, 4, 16);

		_stepHost = new ContentControl();
		_stepHost.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		_stepHost.VerticalContentAlignment = VerticalAlignment.Top;
		_scrollViewer.Content = _stepHost;
		SetRow(_scrollViewer, 2);
		Children.Add(_scrollViewer);

		// Bottom navigation bar
		Border footer = new Border();
		footer.BorderThickness = new Thickness(0, 1, 0, 0);
		footer.Padding = new Thickness(0, 14, 0, 0);
		footer.Margin = new Thickness(0, 6, 0, 0);
		footer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid fg = new Grid();
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_backBtn = UiKit.MakeSecondaryButton("Cancel", "arrow-left", delegate { OnBackClicked(); });
		_backBtn.MinWidth = 108;
		SetColumn(_backBtn, 0);
		fg.Children.Add(_backBtn);

		_footerHint = UiKit.MakeText(
			"Nothing is deleted automatically. Every cleanup action asks for confirmation first.",
			12.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		_footerHint.HorizontalAlignment = HorizontalAlignment.Center;
		_footerHint.VerticalAlignment = VerticalAlignment.Center;
		_footerHint.TextWrapping = TextWrapping.Wrap;
		_footerHint.Margin = new Thickness(16, 0, 16, 0);
		SetColumn(_footerHint, 1);
		fg.Children.Add(_footerHint);

		_nextBtn = UiKit.MakePrimaryButton("Continue", "arrow-right", delegate { OnNextClicked(); });
		_nextBtn.MinWidth = 136;
		SetColumn(_nextBtn, 2);
		fg.Children.Add(_nextBtn);

		footer.Child = fg;
		SetRow(footer, 3);
		Children.Add(footer);

		Unloaded += delegate { StopProgressTimer(); };
		ShowStep(0);
	}

	internal void SetOwnerWindow(Window owner)
	{
		_owner = owner;
	}

	private void SelectItem(FindingItem item)
	{
		bool changed = !object.ReferenceEquals(_selectedItem, item);
		_selectedItem = item;
		if (changed)
			_actionResult = null;
	}

	internal void Configure(Settings settings, IList<DriveMetric> drives, ReportDataset report, bool isDemoMode, string initialDriveRoot = null)
	{
		CancelActiveWork();

		_settings = settings;
		_isDemoMode = isDemoMode;
		_drives = new List<DriveMetric>();
		if (drives != null)
		{
			for (int i = 0; i < drives.Count; i++)
			{
				if (drives[i] != null)
					_drives.Add(drives[i]);
			}
		}
		_report = report;
		_customFolderPath = string.Empty;
		_findings = new List<FindingItem>();
		_selectedItem = null;
		_actionResult = null;
		_scanError = string.Empty;
		_currentStep = 0;

		_demoBadge.Visibility = _isDemoMode ? Visibility.Visible : Visibility.Collapsed;

		// Preselect explicit drive, otherwise the lowest ready drive (most helpful default).
		_selectedDriveRoot = string.Empty;
		if (!string.IsNullOrEmpty(initialDriveRoot))
		{
			string norm = initialDriveRoot.Trim().TrimEnd('\\');
			for (int i = 0; i < _drives.Count; i++)
			{
				if (string.Equals(_drives[i].Root, norm, StringComparison.OrdinalIgnoreCase))
				{
					_selectedDriveRoot = _drives[i].Root;
					break;
				}
			}
		}
		if (string.IsNullOrEmpty(_selectedDriveRoot))
		{
			DriveMetric rec = GetRecommendedDrive();
			if (rec != null)
				_selectedDriveRoot = rec.Root;
		}

		// Populate findings from the supplied dataset right away so direct navigation works cleanly.
		PopulateFindingsFromReport(_report);
		if (_findings.Count > 0)
			SelectItem(PickPreferredReviewItem(_findings));

		ShowStep(0);
	}

	internal void ShowStep(int stepIndex)
	{
		int clamped = stepIndex;
		if (clamped < 0) clamped = 0;
		if (clamped > 5) clamped = 5;

		// Leaving Step 3 while scanning stops active work only when switching away via ShowStep.
		if (_currentStep == 2 && clamped != 2 && _isScanning)
			StopScanInternals();

		_currentStep = clamped;
		RenderStepper();

		if (_currentStep == 3 && _findings.Count == 0)
		{
			PopulateFindingsFromReport(_report);
			if (_selectedItem == null && _findings.Count > 0)
				SelectItem(PickPreferredReviewItem(_findings));
		}
		else if (_currentStep == 4 && _selectedItem == null)
		{
			if (_findings.Count == 0)
				PopulateFindingsFromReport(_report);
			if (_findings.Count > 0)
				SelectItem(PickPreferredReviewItem(_findings));
		}

		switch (_currentStep)
		{
			case 0:
				_stepHost.Content = BuildStep1Location();
				_backBtn.Content = BuildButtonLabel("Cancel", "x", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("Continue", "arrow-right", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = HasSelectedLocation();
				_nextBtn.Visibility = Visibility.Visible;
				_headerSubtitle.Text = "Step 1 of 6 — Choose which drive or folder you want to inspect.";
				_footerHint.Text = _isDemoMode
					? "Demo Mode uses sample drives (C: and D:) — real files are never read."
					: "Select a drive or pick a specific folder to focus the scan.";
				break;

			case 1:
				_stepHost.Content = BuildStep2Focus();
				_backBtn.Content = BuildButtonLabel("Back", "arrow-left", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("Start scan", "play", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = true;
				_nextBtn.Visibility = Visibility.Visible;
				_headerSubtitle.Text = "Step 2 of 6 — Choose what kind of storage usage to investigate.";
				_footerHint.Text = "Duplicate content hashing is opt-in and reads file contents locally.";
				break;

			case 2:
				_stepHost.Content = BuildStep3Analyze();
				_backBtn.Content = BuildButtonLabel("Back", "arrow-left", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("View findings", "arrow-right", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = !_isScanning;
				_nextBtn.Visibility = _isScanning ? Visibility.Collapsed : Visibility.Visible;
				_headerSubtitle.Text = "Step 3 of 6 — Examining your selected location locally.";
				_footerHint.Text = "You can cancel at any time. No files are modified during analysis.";
				break;

			case 3:
				_stepHost.Content = BuildStep4Findings();
				_backBtn.Content = BuildButtonLabel("Back", "arrow-left", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("Review item", "arrow-right", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = _selectedItem != null || _findings.Count > 0;
				_nextBtn.Visibility = Visibility.Visible;
				_headerSubtitle.Text = "Step 4 of 6 — Grouped results explained in plain English.";
				_footerHint.Text = "Select any finding below to inspect its exact path, risk, and allowed actions.";
				break;

			case 4:
				_stepHost.Content = BuildStep5Review();
				_backBtn.Content = BuildButtonLabel("Back to findings", "arrow-left", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("Continue", "arrow-right", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = _selectedItem != null;
				_nextBtn.Visibility = Visibility.Visible;
				_headerSubtitle.Text = "Step 5 of 6 — Review details and safety guidance before acting.";
				_footerHint.Text = _isDemoMode
					? "Demo Mode blocks real cleanup and Explorer actions."
					: "Only eligible project artifacts can be sent to the Recycle Bin.";
				break;

			case 5:
				_stepHost.Content = BuildStep6ConfirmationAndResults();
				_backBtn.Content = BuildButtonLabel("Back to review", "arrow-left", "TextPrimaryBrush");
				_nextBtn.Content = BuildButtonLabel("Back to overview", "layout-grid", "PrimaryBtnFgBrush");
				_nextBtn.IsEnabled = true;
				_nextBtn.Visibility = Visibility.Visible;
				_headerSubtitle.Text = "Step 6 of 6 — Confirmation and honest post-action summary.";
				_footerHint.Text = _isDemoMode
					? "Demo Mode simulation only — nothing on your computer was changed."
					: "Measured free space reflects live drive readings, never estimates.";
				break;
		}

		_scrollViewer.ScrollToTop();
	}

	internal void CancelActiveWork()
	{
		StopScanInternals();
	}

	private void StopScanInternals()
	{
		_isScanning = false;
		ScanRunState run = _activeRun;
		_activeRun = null;
		if (run != null)
		{
			run.Cancelled = true;
			_lastItemsExamined = Interlocked.Read(ref run.ItemsExamined);
			_lastOperation = run.CurrentOperation ?? _lastOperation;
			if (run.Stopwatch != null)
			{
				run.Stopwatch.Stop();
				_lastElapsed = run.Stopwatch.Elapsed;
			}
			if (run.Cts != null)
			{
				try { run.Cts.Cancel(); }
				catch { }
				try { run.Cts.Dispose(); }
				catch { }
				run.Cts = null;
			}
		}
		StopProgressTimer();
		StopCapsuleAnimation();
	}

	private void StopProgressTimer()
	{
		if (_progressTimer != null)
		{
			_progressTimer.Stop();
			_progressTimer = null;
		}
	}

	private void OnBackClicked()
	{
		if (_currentStep == 0)
		{
			CancelActiveWork();
			RaiseClosed();
			return;
		}
		if (_currentStep == 2 && _isScanning)
		{
			CancelActiveWork();
			RaiseToast("Analysis cancelled. No files were changed.", "info");
			ShowStep(1);
			return;
		}
		ShowStep(_currentStep - 1);
	}

	private void OnNextClicked()
	{
		if (_currentStep == 0)
		{
			if (!HasSelectedLocation())
			{
				RaiseToast("Choose a drive or specific folder first.", "warning");
				return;
			}
			ShowStep(1);
			return;
		}
		if (_currentStep == 1)
		{
			StartAnalysis();
			return;
		}
		if (_currentStep == 2)
		{
			ShowStep(3);
			return;
		}
		if (_currentStep == 3)
		{
			if (_selectedItem == null && _findings.Count > 0)
				SelectItem(PickPreferredReviewItem(_findings));
			ShowStep(4);
			return;
		}
		if (_currentStep == 4)
		{
			_actionResult = null;
			ShowStep(5);
			return;
		}
		if (_currentStep == 5)
		{
			RaiseNavigate("Overview");
			RaiseClosed();
		}
	}

	private void RenderStepper()
	{
		Grid grid = new Grid();
		for (int i = 0; i < StepLabels.Length; i++)
		{
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			int stepIdx = i;
			bool isCurrent = (i == _currentStep);
			bool isCompleted = (i < _currentStep);

			Border pill = new Border();
			pill.CornerRadius = DesignTokens.RadiusBadge;
			pill.Padding = new Thickness(10, 6, 10, 6);
			pill.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == StepLabels.Length - 1 ? 0 : 4, 0);
			pill.Cursor = Cursors.Hand;
			pill.Focusable = true;
			pill.SnapsToDevicePixels = true;
			AutomationProperties.SetName(pill, StepLabels[i] + (isCurrent ? " (current step)" : (isCompleted ? " (completed)" : string.Empty)));

			if (isCurrent)
				pill.SetResourceReference(Border.BackgroundProperty, "NavActiveBgBrush");
			else if (isCompleted)
				pill.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			else
				pill.Background = Brushes.Transparent;

			StackPanel row = new StackPanel();
			row.Orientation = Orientation.Horizontal;
			row.HorizontalAlignment = HorizontalAlignment.Center;
			row.VerticalAlignment = VerticalAlignment.Center;

			if (isCompleted)
			{
				Border checkDot = new Border();
				checkDot.Width = 16;
				checkDot.Height = 16;
				checkDot.CornerRadius = new CornerRadius(8);
				checkDot.Margin = new Thickness(0, 0, 6, 0);
				checkDot.VerticalAlignment = VerticalAlignment.Center;
				checkDot.SetResourceReference(Border.BackgroundProperty, "BrandSoftSageBrush");
				FrameworkElement ck = IconLibrary.CreateIconElement("check", 10, "BrandCardInkBrush", 2.4);
				ck.HorizontalAlignment = HorizontalAlignment.Center;
				ck.VerticalAlignment = VerticalAlignment.Center;
				checkDot.Child = ck;
				row.Children.Add(checkDot);
			}

			TextBlock lbl = UiKit.MakeText(
				StepLabels[i],
				12.5,
				isCurrent ? FontWeights.SemiBold : FontWeights.Medium,
				isCurrent ? "NavActiveFgBrush" : (isCompleted ? "TextPrimaryBrush" : "TextMutedBrush"),
				false);
			lbl.VerticalAlignment = VerticalAlignment.Center;
			lbl.TextTrimming = TextTrimming.CharacterEllipsis;
			row.Children.Add(lbl);

			pill.Child = row;
			pill.MouseLeftButtonUp += delegate
			{
				if (_currentStep == 2 && _isScanning && stepIdx != 2)
				{
					CancelActiveWork();
					RaiseToast("Analysis cancelled.", "info");
				}
				ShowStep(stepIdx);
			};
			pill.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.Key == Key.Enter || e.Key == Key.Space)
				{
					if (_currentStep == 2 && _isScanning && stepIdx != 2)
						CancelActiveWork();
					ShowStep(stepIdx);
					e.Handled = true;
				}
			};
			pill.MouseEnter += delegate
			{
				if (!isCurrent)
					pill.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
			};
			pill.MouseLeave += delegate
			{
				if (isCurrent)
					pill.SetResourceReference(Border.BackgroundProperty, "NavActiveBgBrush");
				else if (isCompleted)
					pill.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
				else
					pill.Background = Brushes.Transparent;
			};

			SetColumn(pill, i);
			grid.Children.Add(pill);
		}
		_stepperHost.Child = grid;
	}

	// =========================================================================
	// STEP 1 — Choose location
	// =========================================================================
	private UIElement BuildStep1Location()
	{
		StackPanel stack = new StackPanel();
		stack.MaxWidth = 960;
		stack.HorizontalAlignment = HorizontalAlignment.Left;

		TextBlock heading = UiKit.MakeText(
			"Which drive or folder would you like to check?",
			19,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			false);
		heading.Margin = new Thickness(0, 0, 0, 6);
		stack.Children.Add(heading);

		TextBlock desc = UiKit.MakeText(
			"Start with the drive running low on space, or pick a specific folder to keep the scan fast.",
			13.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		desc.TextWrapping = TextWrapping.Wrap;
		desc.Margin = new Thickness(0, 0, 0, 18);
		stack.Children.Add(desc);

		DriveMetric recommended = GetRecommendedDrive();

		if (_drives.Count == 0)
		{
			stack.Children.Add(UiKit.MakeEmptyState(
				"hard-drive",
				"No drives detected",
				"Choose a specific folder below or return to the dashboard to refresh drive status.",
				null,
				null));
		}
		else
		{
			Grid driveGrid = new Grid();
			int cols = _drives.Count >= 2 ? 2 : 1;
			for (int c = 0; c < cols; c++)
				driveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

			int rows = (_drives.Count + cols - 1) / cols;
			for (int r = 0; r < rows; r++)
				driveGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

			for (int i = 0; i < _drives.Count; i++)
			{
				DriveMetric dm = _drives[i];
				bool isRec = (recommended != null && string.Equals(recommended.Root, dm.Root, StringComparison.OrdinalIgnoreCase));
				bool isSelected = string.IsNullOrEmpty(_customFolderPath)
					&& string.Equals(_selectedDriveRoot, dm.Root, StringComparison.OrdinalIgnoreCase);

				Border card = BuildDriveCard(dm, isRec, isSelected);
				int col = i % cols;
				int row = i / cols;
				card.Margin = new Thickness(col == 0 ? 0 : 8, row == 0 ? 0 : 12, col == cols - 1 ? 0 : 8, 0);
				SetColumn(card, col);
				SetRow(card, row);
				driveGrid.Children.Add(card);
			}
			stack.Children.Add(driveGrid);
		}

		// Specific folder picker row
		Border customBox = new Border();
		customBox.CornerRadius = DesignTokens.RadiusPanel;
		customBox.BorderThickness = new Thickness(!string.IsNullOrEmpty(_customFolderPath) ? 2 : 1);
		customBox.Padding = new Thickness(18, 16, 18, 16);
		customBox.Margin = new Thickness(0, 16, 0, 0);
		customBox.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		customBox.SetResourceReference(Border.BorderBrushProperty, !string.IsNullOrEmpty(_customFolderPath) ? "FocusRingBrush" : "BorderSubtleBrush");

		Grid cg = new Grid();
		cg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		cg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconWrap = new Border();
		iconWrap.Width = 40;
		iconWrap.Height = 40;
		iconWrap.CornerRadius = new CornerRadius(10);
		iconWrap.Margin = new Thickness(0, 0, 14, 0);
		iconWrap.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		FrameworkElement folderIc = IconLibrary.CreateIconElement("folder-open", 19, "TextPrimaryBrush", 1.8);
		folderIc.HorizontalAlignment = HorizontalAlignment.Center;
		folderIc.VerticalAlignment = VerticalAlignment.Center;
		iconWrap.Child = folderIc;
		SetColumn(iconWrap, 0);
		cg.Children.Add(iconWrap);

		StackPanel cText = new StackPanel();
		cText.VerticalAlignment = VerticalAlignment.Center;
		cText.Children.Add(UiKit.MakeText("Or inspect a specific folder", 14, FontWeights.SemiBold, "TextPrimaryBrush", false));
		string subLine = string.IsNullOrEmpty(_customFolderPath)
			? "Useful for checking a single Projects, Downloads, or Media directory."
			: _customFolderPath;
		TextBlock cSub = UiKit.MakeText(subLine, 12.5, FontWeights.Normal, string.IsNullOrEmpty(_customFolderPath) ? "TextMutedBrush" : "TextPrimaryBrush", !string.IsNullOrEmpty(_customFolderPath));
		cSub.TextWrapping = TextWrapping.Wrap;
		cSub.Margin = new Thickness(0, 2, 0, 0);
		cText.Children.Add(cSub);
		SetColumn(cText, 1);
		cg.Children.Add(cText);

		StackPanel cActions = new StackPanel();
		cActions.Orientation = Orientation.Horizontal;
		cActions.VerticalAlignment = VerticalAlignment.Center;
		cActions.Margin = new Thickness(14, 0, 0, 0);

		if (!string.IsNullOrEmpty(_customFolderPath))
		{
			Button clearBtn = UiKit.MakeGhostButton("Clear", "x", delegate
			{
				_customFolderPath = string.Empty;
				ShowStep(0);
			});
			clearBtn.Margin = new Thickness(0, 0, 8, 0);
			cActions.Children.Add(clearBtn);
		}

		Button pickBtn = UiKit.MakeSecondaryButton("Choose a specific folder", "folder", delegate { PickCustomFolder(); });
		cActions.Children.Add(pickBtn);
		SetColumn(cActions, 2);
		cg.Children.Add(cActions);

		customBox.Child = cg;
		stack.Children.Add(customBox);

		return stack;
	}

	private Border BuildDriveCard(DriveMetric dm, bool isRecommended, bool isSelected)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusMetricCard;
		card.BorderThickness = new Thickness(isSelected ? 2 : 1);
		card.Padding = new Thickness(20);
		card.Cursor = dm.Ready ? Cursors.Hand : Cursors.Arrow;
		card.Focusable = dm.Ready;
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, isSelected ? "FocusRingBrush" : "BorderSubtleBrush");

		StackPanel sp = new StackPanel();

		// Top row: icon + drive label/letter + radio check
		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border icBadge = new Border();
		icBadge.Width = 42;
		icBadge.Height = 42;
		icBadge.CornerRadius = new CornerRadius(12);
		icBadge.Margin = new Thickness(0, 0, 12, 0);
		icBadge.SetResourceReference(Border.BackgroundProperty, dm.LowSpace ? "BrandButterYellowBrush" : "BrandPowderBlueBrush");
		FrameworkElement ic = IconLibrary.CreateIconElement("hard-drive", 20, "BrandCardInkBrush", 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		icBadge.Child = ic;
		SetColumn(icBadge, 0);
		top.Children.Add(icBadge);

		StackPanel nameCol = new StackPanel();
		nameCol.VerticalAlignment = VerticalAlignment.Center;
		TextBlock labelTxt = UiKit.MakeText(
			(string.IsNullOrEmpty(dm.Label) ? "Local Disk" : dm.Label) + " (" + dm.Root + ")",
			15.5,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			false);
		labelTxt.TextTrimming = TextTrimming.CharacterEllipsis;
		nameCol.Children.Add(labelTxt);
		nameCol.Children.Add(UiKit.MakeText(
			dm.Ready ? (dm.DriveTypeText ?? "Fixed") + " drive" : "Unavailable",
			12,
			FontWeights.Normal,
			"TextMutedBrush",
			false));
		SetColumn(nameCol, 1);
		top.Children.Add(nameCol);

		Border radio = BuildRadioIndicator(isSelected);
		radio.VerticalAlignment = VerticalAlignment.Top;
		SetColumn(radio, 2);
		top.Children.Add(radio);
		sp.Children.Add(top);

		// Badges row: "Needs attention" ONLY on drives below threshold!
		WrapPanel badges = new WrapPanel();
		badges.Margin = new Thickness(0, 12, 0, 10);
		if (dm.Ready && dm.LowSpace)
		{
			Border attn = UiKit.MakeStatusBadge("Needs attention", "warning");
			attn.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(attn);
		}
		else if (dm.Ready)
		{
			Border ok = UiKit.MakeStatusBadge("Healthy", "success");
			ok.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(ok);
		}
		if (isRecommended && dm.Ready && dm.LowSpace)
		{
			Border rec = UiKit.MakeStatusBadge("Recommended", "info");
			rec.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(rec);
		}
		sp.Children.Add(badges);

		if (dm.Ready)
		{
			string usedBrush = dm.LowSpace ? "ChartWarningBrush" : "ChartAvailableBrush";
			double usedFrac = dm.TotalBytes > 0 ? ((double)dm.UsedBytes / dm.TotalBytes) : 0.0;
			sp.Children.Add(UiKit.MakeUsageBar(usedFrac, usedBrush, 8));

			Grid stats = new Grid();
			stats.Margin = new Thickness(0, 10, 0, 0);
			stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			stats.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			TextBlock freeTxt = UiKit.MakeText(
				string.Format(CultureInfo.InvariantCulture, "{0} free ({1:F1}%)", AppServices.FormatGiB(dm.FreeBytes), dm.FreePercent),
				13,
				FontWeights.Medium,
				dm.LowSpace ? "WarningFgBrush" : "TextPrimaryBrush",
				true);
			SetColumn(freeTxt, 0);
			stats.Children.Add(freeTxt);

			TextBlock capTxt = UiKit.MakeText(
				AppServices.FormatGiB(dm.TotalBytes) + " total",
				12.5,
				FontWeights.Normal,
				"TextMutedBrush",
				true);
			SetColumn(capTxt, 1);
			stats.Children.Add(capTxt);

			sp.Children.Add(stats);
		}
		else
		{
			sp.Children.Add(UiKit.MakeText(
				string.IsNullOrEmpty(dm.StatusMessage) ? "Drive is not ready." : dm.StatusMessage,
				12.5,
				FontWeights.Normal,
				"TextMutedBrush",
				false));
		}

		card.Child = sp;

		if (dm.Ready)
		{
			AutomationProperties.SetName(card, (dm.Label ?? "Drive") + " " + dm.Root + (dm.LowSpace ? ", needs attention" : ", healthy"));
			card.MouseLeftButtonUp += delegate
			{
				_customFolderPath = string.Empty;
				_selectedDriveRoot = dm.Root;
				ShowStep(0);
			};
			card.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.Key == Key.Enter || e.Key == Key.Space)
				{
					_customFolderPath = string.Empty;
					_selectedDriveRoot = dm.Root;
					ShowStep(0);
					e.Handled = true;
				}
			};
			card.MouseEnter += delegate
			{
				if (!isSelected)
					card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
			};
			card.MouseLeave += delegate
			{
				if (!isSelected)
					card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			};
		}

		return card;
	}

	private void PickCustomFolder()
	{
		if (_isDemoMode)
		{
			_customFolderPath = @"C:\Sample\Projects";
			RaiseToast("Demo Mode selected sample folder C:\\Sample\\Projects (real disk not accessed).", "info");
			ShowStep(0);
			return;
		}

		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a local folder to investigate with Storage Watch.";
			dlg.ShowNewFolderButton = false;
			if (!string.IsNullOrEmpty(_selectedDriveRoot))
				dlg.SelectedPath = _selectedDriveRoot + "\\";
			System.Windows.Forms.DialogResult dr = dlg.ShowDialog();
			if (dr == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
			{
				_customFolderPath = dlg.SelectedPath;
				ShowStep(0);
			}
		}
	}

	// =========================================================================
	// STEP 2 — Choose what to investigate
	// =========================================================================
	private UIElement BuildStep2Focus()
	{
		StackPanel stack = new StackPanel();
		stack.MaxWidth = 860;
		stack.HorizontalAlignment = HorizontalAlignment.Left;

		WrapPanel locRow = new WrapPanel();
		locRow.Margin = new Thickness(0, 0, 0, 12);
		Border locBadge = UiKit.MakeStatusBadge("Location: " + GetSelectedLocationDisplay(), "info");
		locRow.Children.Add(locBadge);
		stack.Children.Add(locRow);

		TextBlock heading = UiKit.MakeText(
			"What would you like to investigate?",
			19,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			false);
		heading.Margin = new Thickness(0, 0, 0, 6);
		stack.Children.Add(heading);

		TextBlock desc = UiKit.MakeText(
			"Pick a single focus so results stay clear and actionable. Every scan is strictly read-only.",
			13.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		desc.TextWrapping = TextWrapping.Wrap;
		desc.Margin = new Thickness(0, 0, 0, 16);
		stack.Children.Add(desc);

		for (int i = 0; i < FocusOptions.Length; i++)
		{
			FocusOption opt = FocusOptions[i];
			bool selected = (opt.Mode == _selectedFocus);
			Border card = BuildFocusCard(opt, selected);
			card.Margin = new Thickness(0, 0, 0, 10);
			stack.Children.Add(card);
		}

		return stack;
	}

	private Border BuildFocusCard(FocusOption opt, bool isSelected)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.BorderThickness = new Thickness(isSelected ? 2 : 1);
		card.Padding = new Thickness(18, 14, 18, 14);
		card.Cursor = Cursors.Hand;
		card.Focusable = true;
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, isSelected ? "SurfaceElevatedBrush" : "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, isSelected ? "FocusRingBrush" : "BorderSubtleBrush");
		AutomationProperties.SetName(card, opt.Title + ". " + opt.Description);

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconWrap = new Border();
		iconWrap.Width = 40;
		iconWrap.Height = 40;
		iconWrap.CornerRadius = new CornerRadius(11);
		iconWrap.Margin = new Thickness(0, 0, 14, 0);
		iconWrap.SetResourceReference(Border.BackgroundProperty, GetFocusIconBgKey(opt.BadgeTone));
		string icFg = (opt.BadgeTone == "neutral") ? "TextPrimaryBrush" : "BrandCardInkBrush";
		FrameworkElement ic = IconLibrary.CreateIconElement(opt.IconName, 19, icFg, 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconWrap.Child = ic;
		SetColumn(iconWrap, 0);
		g.Children.Add(iconWrap);

		StackPanel textCol = new StackPanel();
		textCol.VerticalAlignment = VerticalAlignment.Center;
		TextBlock title = UiKit.MakeText(opt.Title, 14.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		textCol.Children.Add(title);
		TextBlock sub = UiKit.MakeText(opt.Description, 12.5, FontWeights.Normal, "TextMutedBrush", false);
		sub.TextWrapping = TextWrapping.Wrap;
		sub.Margin = new Thickness(0, 2, 0, 0);
		textCol.Children.Add(sub);
		SetColumn(textCol, 1);
		g.Children.Add(textCol);

		Border modeBadge = UiKit.MakeStatusBadge(opt.ScanModeLabel, "neutral");
		modeBadge.Margin = new Thickness(14, 0, 14, 0);
		modeBadge.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(modeBadge, 2);
		g.Children.Add(modeBadge);

		Border radio = BuildRadioIndicator(isSelected);
		radio.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(radio, 3);
		g.Children.Add(radio);

		card.Child = g;
		card.MouseLeftButtonUp += delegate
		{
			_selectedFocus = opt.Mode;
			ShowStep(1);
		};
		card.KeyDown += delegate(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Enter || e.Key == Key.Space)
			{
				_selectedFocus = opt.Mode;
				ShowStep(1);
				e.Handled = true;
			}
		};
		card.MouseEnter += delegate
		{
			if (!isSelected)
				card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
		};
		card.MouseLeave += delegate
		{
			if (!isSelected)
				card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		};

		return card;
	}

	// =========================================================================
	// STEP 3 — Analyze (calm indeterminate progress card)
	// =========================================================================
	private void StartAnalysis()
	{
		CancelActiveWork();
		_scanError = string.Empty;
		_lastItemsExamined = 0;
		_lastElapsed = TimeSpan.Zero;

		FocusOption focus = GetFocusOption(_selectedFocus);
		ScanRunState run = new ScanRunState();
		run.Stopwatch = Stopwatch.StartNew();
		run.CurrentOperation = _isDemoMode
			? "Inspecting isolated sample dataset (simulated)..."
			: "Starting " + focus.ScanModeLabel.ToLowerInvariant() + " analysis...";
		_lastOperation = run.CurrentOperation;
		_activeRun = run;
		_isScanning = true;
		int startGeneration = AppExecutionContext.Generation;

		ShowStep(2);

		if (_isDemoMode || AppExecutionContext.IsSampleMode)
		{
			DispatcherTimer demoTimer = new DispatcherTimer();
			demoTimer.Interval = TimeSpan.FromMilliseconds(180);
			_progressTimer = demoTimer;
			demoTimer.Tick += delegate
			{
				if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration)
				{
					demoTimer.Stop();
					return;
				}
				run.DemoTickCount++;
				if (run.DemoTickCount == 1)
				{
					Interlocked.Exchange(ref run.ItemsExamined, 1420);
					run.CurrentOperation = "Reading synthetic folder metadata...";
				}
				else if (run.DemoTickCount == 2)
				{
					Interlocked.Exchange(ref run.ItemsExamined, 4890);
					run.CurrentOperation = "Grouping sample items and checking nested paths...";
				}
				else if (run.DemoTickCount == 3)
				{
					Interlocked.Exchange(ref run.ItemsExamined, 9340);
					run.CurrentOperation = "Classifying developer build files and caches...";
				}
				else
				{
					Interlocked.Exchange(ref run.ItemsExamined, 12840);
					run.CurrentOperation = "Sample analysis complete.";
					StopScanInternals();
					PopulateFindingsFromReport(_report);
					SelectItem(_findings.Count > 0 ? PickPreferredReviewItem(_findings) : null);
					ShowStep(3);
					return;
				}
				UpdateLiveProgressText();
			};
			demoTimer.Start();
			return;
		}

		// Real mode background analysis (never blocks UI thread, cancellable anytime).
		string targetPath = GetSelectedLocationPath();
		FocusMode mode = _selectedFocus;
		Settings settings = _settings;
		ReportDataset existingReport = _report;

		CancellationTokenSource cts = new CancellationTokenSource();
		run.Cts = cts;
		CancellationToken token = cts.Token;

		DispatcherTimer liveTimer = new DispatcherTimer();
		liveTimer.Interval = TimeSpan.FromMilliseconds(200);
		_progressTimer = liveTimer;
		liveTimer.Tick += delegate
		{
			if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration)
			{
				liveTimer.Stop();
				return;
			}
			UpdateLiveProgressText();
		};
		liveTimer.Start();

		Task.Run(delegate
		{
			try
			{
				if (mode == FocusMode.DuplicateFiles)
				{
					run.CurrentOperation = "Hashing file contents to identify true duplicates...";
					DuplicateReport dup = Duplicates.Find(
						targetPath,
						1024L * 1024L,
						token,
						delegate(string status)
						{
							if (!run.Cancelled && !string.IsNullOrEmpty(status))
								run.CurrentOperation = status;
						},
						settings);
					Interlocked.Exchange(ref run.ItemsExamined, dup.FilesScanned);
					List<FindingItem> built = BuildFindingsFromDuplicates(dup);
					Dispatcher.BeginInvoke(new Action(delegate
					{
						if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration || token.IsCancellationRequested)
							return;
						StopScanInternals();
						_findings = built;
						SelectItem(_findings.Count > 0 ? PickPreferredReviewItem(_findings) : null);
						ShowStep(3);
					}));
				}
				else if (mode == FocusMode.RecentlyGrowing || mode == FocusMode.DeveloperFiles || mode == FocusMode.AppManaged)
				{
					run.CurrentOperation = "Reviewing saved scan snapshot for " + targetPath + "...";
					Thread.Sleep(250);
					token.ThrowIfCancellationRequested();
					List<FindingItem> built = BuildFindingsFromReportInternal(existingReport, mode, targetPath);
					Interlocked.Exchange(ref run.ItemsExamined, built.Count);
					Dispatcher.BeginInvoke(new Action(delegate
					{
						if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration || token.IsCancellationRequested)
							return;
						StopScanInternals();
						_findings = built;
						SelectItem(_findings.Count > 0 ? PickPreferredReviewItem(_findings) : null);
						ShowStep(3);
					}));
				}
				else
				{
					run.CurrentOperation = "Scanning folder metadata (read-only)...";
					Analysis analysis = Analysis.Run(
						targetPath,
						token,
						delegate(long count)
						{
							if (!run.Cancelled)
								Interlocked.Exchange(ref run.ItemsExamined, count);
						},
						true,
						100,
						settings);
					List<FindingItem> built = BuildFindingsFromAnalysis(analysis);
					Dispatcher.BeginInvoke(new Action(delegate
					{
						if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration || token.IsCancellationRequested)
							return;
						StopScanInternals();
						_findings = built;
						SelectItem(_findings.Count > 0 ? PickPreferredReviewItem(_findings) : null);
						ShowStep(3);
					}));
				}
			}
			catch (OperationCanceledException)
			{
				// Handled cleanly by CancelActiveWork.
			}
			catch (Exception ex)
			{
				Dispatcher.BeginInvoke(new Action(delegate
				{
					if (run.Cancelled || _activeRun != run || AppExecutionContext.Generation != startGeneration || token.IsCancellationRequested)
						return;
					StopScanInternals();
					_scanError = ex.Message;
					ShowStep(2);
				}));
			}
		}, token);
	}

	private UIElement BuildStep3Analyze()
	{
		StackPanel outer = new StackPanel();
		outer.HorizontalAlignment = HorizontalAlignment.Center;
		outer.MaxWidth = 680;
		outer.Margin = new Thickness(0, 24, 0, 0);

		if (!string.IsNullOrEmpty(_scanError))
		{
			outer.Children.Add(UiKit.MakeErrorState(
				"Could not finish analyzing this location",
				_scanError,
				"Try again",
				delegate { StartAnalysis(); }));
			return outer;
		}

		FocusOption focus = GetFocusOption(_selectedFocus);

		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusDialog;
		card.BorderThickness = new Thickness(1);
		card.Padding = new Thickness(28, 28, 28, 24);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel body = new StackPanel();

		// Top badge row
		Grid topRow = new Grid();
		topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border icCircle = new Border();
		icCircle.Width = 44;
		icCircle.Height = 44;
		icCircle.CornerRadius = new CornerRadius(22);
		icCircle.Margin = new Thickness(0, 0, 14, 0);
		icCircle.SetResourceReference(Border.BackgroundProperty, "BrandPowderBlueBrush");
		FrameworkElement ic = IconLibrary.CreateIconElement("search", 20, "BrandCardInkBrush", 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		icCircle.Child = ic;
		SetColumn(icCircle, 0);
		topRow.Children.Add(icCircle);

		StackPanel titleCol = new StackPanel();
		titleCol.VerticalAlignment = VerticalAlignment.Center;
		titleCol.Children.Add(UiKit.MakeText(
			_isScanning ? "Analyzing your selected location" : "Analysis ready",
			19,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			false));
		_scanOpText = UiKit.MakeText(
			_isScanning ? (_activeRun != null ? _activeRun.CurrentOperation : _lastOperation) : "Review the grouped findings when you are ready.",
			13,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		_scanOpText.TextWrapping = TextWrapping.Wrap;
		_scanOpText.Margin = new Thickness(0, 2, 0, 0);
		titleCol.Children.Add(_scanOpText);
		SetColumn(titleCol, 1);
		topRow.Children.Add(titleCol);

		Border scanModeBadge = UiKit.MakeStatusBadge(focus.ScanModeLabel, "info");
		scanModeBadge.VerticalAlignment = VerticalAlignment.Top;
		scanModeBadge.Margin = new Thickness(12, 2, 0, 0);
		SetColumn(scanModeBadge, 2);
		topRow.Children.Add(scanModeBadge);

		body.Children.Add(topRow);

		// Indeterminate progress bar (NEVER shows a fake percentage)
		_scanTrack = new Border();
		_scanTrack.Height = 8;
		_scanTrack.CornerRadius = new CornerRadius(4);
		_scanTrack.ClipToBounds = true;
		_scanTrack.Margin = new Thickness(0, 24, 0, 6);
		_scanTrack.SetResourceReference(Border.BackgroundProperty, "BarTrackBrush");
		AutomationProperties.SetName(_scanTrack, "Analysis in progress, indeterminate");

		_scanCapsule = new Border();
		_scanCapsule.Width = 140;
		_scanCapsule.Height = 8;
		_scanCapsule.CornerRadius = new CornerRadius(4);
		_scanCapsule.HorizontalAlignment = HorizontalAlignment.Left;
		_scanCapsule.SetResourceReference(Border.BackgroundProperty, "ChartCapacityBrush");
		_scanCapsuleTransform = new TranslateTransform(0, 0);
		_scanCapsule.RenderTransform = _scanCapsuleTransform;
		_scanTrack.Child = _scanCapsule;
		_scanTrack.Loaded += delegate { StartCapsuleAnimation(); };
		_scanTrack.SizeChanged += delegate { StartCapsuleAnimation(); };

		body.Children.Add(_scanTrack);

		TextBlock honestNote = UiKit.MakeText(
			"Progress is indeterminate because total folder count is unknown until enumeration finishes.",
			11.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		honestNote.Margin = new Thickness(0, 0, 0, 20);
		body.Children.Add(honestNote);

		// 3-cell metadata grid
		Grid meta = new Grid();
		meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
		meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border locCell = MakeMetaCell("Location", GetSelectedLocationDisplay(), true);
		locCell.ToolTip = GetSelectedLocationPath();
		locCell.Margin = new Thickness(0, 0, 6, 0);
		SetColumn(locCell, 0);
		meta.Children.Add(locCell);

		TextBlock countVal;
		long currentCount = _activeRun != null ? Interlocked.Read(ref _activeRun.ItemsExamined) : _lastItemsExamined;
		Border countCell = MakeMetaCellWithRef(
			"Files examined",
			currentCount.ToString("N0", CultureInfo.InvariantCulture),
			true,
			out countVal);
		_scanCountText = countVal;
		countCell.Margin = new Thickness(3, 0, 3, 0);
		SetColumn(countCell, 1);
		meta.Children.Add(countCell);

		TextBlock elapsedVal;
		Border elapsedCell = MakeMetaCellWithRef(
			"Elapsed time",
			FormatElapsed(),
			true,
			out elapsedVal);
		_scanElapsedText = elapsedVal;
		elapsedCell.Margin = new Thickness(6, 0, 0, 0);
		SetColumn(elapsedCell, 2);
		meta.Children.Add(elapsedCell);

		body.Children.Add(meta);

		// Cancel button row
		StackPanel btnRow = new StackPanel();
		btnRow.Orientation = Orientation.Horizontal;
		btnRow.HorizontalAlignment = HorizontalAlignment.Right;
		btnRow.Margin = new Thickness(0, 22, 0, 0);

		if (_isScanning)
		{
			Button cancelBtn = UiKit.MakeSecondaryButton("Cancel", "x", delegate
			{
				CancelActiveWork();
				RaiseToast("Analysis cancelled. No files were changed.", "info");
				ShowStep(1);
			});
			btnRow.Children.Add(cancelBtn);
		}
		else
		{
			Button rescanBtn = UiKit.MakeSecondaryButton("Run scan now", "play", delegate { StartAnalysis(); });
			rescanBtn.Margin = new Thickness(0, 0, 10, 0);
			btnRow.Children.Add(rescanBtn);

			Button viewBtn = UiKit.MakePrimaryButton("View findings", "arrow-right", delegate { ShowStep(3); });
			btnRow.Children.Add(viewBtn);
		}
		body.Children.Add(btnRow);

		card.Child = body;
		outer.Children.Add(card);
		return outer;
	}

	private void StartCapsuleAnimation()
	{
		if (_scanCapsule == null || _scanCapsuleTransform == null || _scanTrack == null)
			return;
		double trackWidth = _scanTrack.ActualWidth;
		if (trackWidth <= 0)
			return;

		double capsuleWidth = Math.Min(160.0, Math.Max(72.0, trackWidth * 0.28));
		_scanCapsule.Width = capsuleWidth;
		double maxTravel = Math.Max(0, trackWidth - capsuleWidth);

		if (DesignTokens.ReducedMotion || !_isScanning)
		{
			_scanCapsuleTransform.BeginAnimation(TranslateTransform.XProperty, null);
			_scanCapsuleTransform.X = _isScanning ? maxTravel * 0.36 : maxTravel * 0.5;
			return;
		}

		DoubleAnimation anim = new DoubleAnimation();
		anim.From = 0;
		anim.To = maxTravel;
		anim.Duration = TimeSpan.FromMilliseconds(1250);
		anim.AutoReverse = true;
		anim.RepeatBehavior = RepeatBehavior.Forever;
		anim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
		_scanCapsuleTransform.BeginAnimation(TranslateTransform.XProperty, anim);
	}

	private void StopCapsuleAnimation()
	{
		if (_scanCapsuleTransform != null)
			_scanCapsuleTransform.BeginAnimation(TranslateTransform.XProperty, null);
	}

	private void UpdateLiveProgressText()
	{
		ScanRunState run = _activeRun;
		if (_scanOpText != null)
			_scanOpText.Text = run != null ? run.CurrentOperation : _lastOperation;
		if (_scanCountText != null)
		{
			long cnt = run != null ? Interlocked.Read(ref run.ItemsExamined) : _lastItemsExamined;
			_scanCountText.Text = cnt.ToString("N0", CultureInfo.InvariantCulture);
		}
		if (_scanElapsedText != null)
			_scanElapsedText.Text = FormatElapsed();
	}

	private string FormatElapsed()
	{
		TimeSpan ts;
		if (_activeRun != null && _activeRun.Stopwatch != null)
			ts = _activeRun.Stopwatch.Elapsed;
		else
			ts = _lastElapsed;
		return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", (int)ts.TotalMinutes, ts.Seconds);
	}

	// =========================================================================
	// STEP 4 — Explain findings (grouped, non-double-counted)
	// =========================================================================
	private UIElement BuildStep4Findings()
	{
		StackPanel stack = new StackPanel();
		stack.MaxWidth = 980;
		stack.HorizontalAlignment = HorizontalAlignment.Left;

		FocusOption focus = GetFocusOption(_selectedFocus);

		WrapPanel metaBadges = new WrapPanel();
		metaBadges.Margin = new Thickness(0, 0, 0, 12);
		Border locPill = UiKit.MakeStatusBadge(GetSelectedLocationDisplay(), "info");
		locPill.Margin = new Thickness(0, 0, 8, 4);
		metaBadges.Children.Add(locPill);
		Border focusPill = UiKit.MakeStatusBadge(focus.Title, "neutral");
		focusPill.Margin = new Thickness(0, 0, 8, 4);
		metaBadges.Children.Add(focusPill);
		if (_selectedFocus == FocusMode.RecentlyGrowing || _selectedFocus == FocusMode.DeveloperFiles || _selectedFocus == FocusMode.AppManaged)
		{
			Border snapPill = UiKit.MakeStatusBadge("From your saved scan snapshot", "neutral");
			snapPill.Margin = new Thickness(0, 0, 8, 4);
			metaBadges.Children.Add(snapPill);
		}
		if (_isDemoMode)
		{
			Border demoPill = UiKit.MakeStatusBadge("Simulated sample data", "yellow");
			demoPill.Margin = new Thickness(0, 0, 8, 4);
			metaBadges.Children.Add(demoPill);
		}
		stack.Children.Add(metaBadges);

		// Required honest distinction note
		Border noteBanner = new Border();
		noteBanner.CornerRadius = DesignTokens.RadiusInput;
		noteBanner.BorderThickness = new Thickness(1);
		noteBanner.Padding = new Thickness(14, 11, 14, 11);
		noteBanner.Margin = new Thickness(0, 0, 0, 18);
		noteBanner.SetResourceReference(Border.BackgroundProperty, "InfoBgBrush");
		noteBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid ng = new Grid();
		ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		ng.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		FrameworkElement infoIc = IconLibrary.CreateIconElement("info", 16, "InfoFgBrush", 1.8);
		infoIc.VerticalAlignment = VerticalAlignment.Top;
		infoIc.Margin = new Thickness(0, 2, 10, 0);
		SetColumn(infoIc, 0);
		ng.Children.Add(infoIc);

		TextBlock noteTxt = UiKit.MakeText(
			"Measured usage \u2260 guaranteed free space. Recycled items stay on disk until you empty the Recycle Bin, and hard links share space.",
			12.5,
			FontWeights.Medium,
			"InfoFgBrush",
			false);
		noteTxt.TextWrapping = TextWrapping.Wrap;
		SetColumn(noteTxt, 1);
		ng.Children.Add(noteTxt);
		noteBanner.Child = ng;
		stack.Children.Add(noteBanner);

		if (_findings.Count == 0)
		{
			stack.Children.Add(UiKit.MakeEmptyState(
				"check-circle-2",
				"No items matched this focus",
				"Try switching back to choose a different location or investigation focus.",
				"Change focus",
				delegate { ShowStep(1); }));
			return stack;
		}

		// Render the 5 required grouped categories
		FindingCategory[] order = new FindingCategory[]
		{
			FindingCategory.GeneratedProjectFiles,
			FindingCategory.LargePersonalFolders,
			FindingCategory.DuplicateFiles,
			FindingCategory.AppManagedStorage,
			FindingCategory.ProtectedOrUnknown
		};

		for (int i = 0; i < order.Length; i++)
		{
			FindingCategory cat = order[i];
			List<FindingItem> groupItems = _findings.Where(f => f.Category == cat).OrderByDescending(f => f.SizeBytes).ToList();
			if (groupItems.Count == 0)
				continue;

			Border groupCard = BuildFindingGroupCard(cat, groupItems);
			groupCard.Margin = new Thickness(0, 0, 0, 14);
			stack.Children.Add(groupCard);
		}

		return stack;
	}

	private Border BuildFindingGroupCard(FindingCategory category, List<FindingItem> items)
	{
		string title;
		string description;
		string iconName;
		string badgeTone;
		GetCategoryMeta(category, out title, out description, out iconName, out badgeTone);

		bool hadOverlap;
		long dedupTotal = ComputeDeduplicatedTotal(items, out hadOverlap);

		StackPanel inner = new StackPanel();

		// Group header
		Grid header = new Grid();
		header.Margin = new Thickness(18, 15, 18, 13);
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconBadge = new Border();
		iconBadge.Width = 36;
		iconBadge.Height = 36;
		iconBadge.CornerRadius = new CornerRadius(10);
		iconBadge.Margin = new Thickness(0, 0, 12, 0);
		iconBadge.SetResourceReference(Border.BackgroundProperty, GetFocusIconBgKey(badgeTone));
		string fgKey = (badgeTone == "neutral" || badgeTone == "critical") ? "TextPrimaryBrush" : "BrandCardInkBrush";
		FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 17, fgKey, 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconBadge.Child = ic;
		SetColumn(iconBadge, 0);
		header.Children.Add(iconBadge);

		StackPanel titleCol = new StackPanel();
		titleCol.VerticalAlignment = VerticalAlignment.Center;
		WrapPanel tRow = new WrapPanel();
		TextBlock gTitle = UiKit.MakeText(title, 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		gTitle.Margin = new Thickness(0, 0, 8, 0);
		tRow.Children.Add(gTitle);
		Border cntBadge = UiKit.MakeStatusBadge(items.Count + (items.Count == 1 ? " item" : " items"), "neutral");
		tRow.Children.Add(cntBadge);
		titleCol.Children.Add(tRow);

		string subDesc = hadOverlap
			? description + " Nested folders are counted once in totals."
			: description;
		TextBlock gSub = UiKit.MakeText(subDesc, 12, FontWeights.Normal, "TextMutedBrush", false);
		gSub.TextWrapping = TextWrapping.Wrap;
		gSub.Margin = new Thickness(0, 2, 0, 0);
		titleCol.Children.Add(gSub);
		SetColumn(titleCol, 1);
		header.Children.Add(titleCol);

		TextBlock totalTxt = UiKit.MakeText(
			Analysis.Format(dedupTotal),
			15,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			true);
		totalTxt.VerticalAlignment = VerticalAlignment.Center;
		totalTxt.Margin = new Thickness(12, 0, 0, 0);
		SetColumn(totalTxt, 2);
		header.Children.Add(totalTxt);

		inner.Children.Add(header);

		// Rows
		for (int i = 0; i < items.Count; i++)
		{
			FindingItem item = items[i];
			Border sep = new Border();
			sep.Height = 1;
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			inner.Children.Add(sep);

			Border rowBorder = BuildFindingRow(item);
			inner.Children.Add(rowBorder);
		}

		return UiKit.MakeSectionCard(inner, new Thickness(0));
	}

	private Border BuildFindingRow(FindingItem item)
	{
		bool isSelected = (_selectedItem != null && string.Equals(_selectedItem.FullPath, item.FullPath, StringComparison.OrdinalIgnoreCase));

		Border row = new Border();
		row.Padding = new Thickness(18, 12, 16, 12);
		row.Cursor = Cursors.Hand;
		row.Focusable = true;
		row.SnapsToDevicePixels = true;
		if (isSelected)
			row.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
		else
			row.Background = Brushes.Transparent;

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel infoCol = new StackPanel();
		infoCol.VerticalAlignment = VerticalAlignment.Center;
		infoCol.Margin = new Thickness(0, 0, 12, 0);

		TextBlock nameTxt = UiKit.MakeText(item.Name, 13.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		nameTxt.TextTrimming = TextTrimming.CharacterEllipsis;
		infoCol.Children.Add(nameTxt);

		TextBlock pathTxt = UiKit.MakeText(item.FullPath, 11.5, FontWeights.Normal, "TextMutedBrush", true);
		pathTxt.TextTrimming = TextTrimming.CharacterEllipsis;
		pathTxt.ToolTip = item.FullPath;
		pathTxt.Margin = new Thickness(0, 2, 0, 0);
		infoCol.Children.Add(pathTxt);
		SetColumn(infoCol, 0);
		g.Children.Add(infoCol);

		Border riskBadge = UiKit.MakeStatusBadge(
			item.IsHardLinkOnly ? "Hard link \u2014 0 B" : item.ClassificationLabel,
			item.IsHardLinkOnly ? "neutral" : item.RiskTone);
		riskBadge.VerticalAlignment = VerticalAlignment.Center;
		riskBadge.Margin = new Thickness(0, 0, 14, 0);
		SetColumn(riskBadge, 1);
		g.Children.Add(riskBadge);

		TextBlock sizeTxt = UiKit.MakeText(
			Analysis.Format(item.SizeBytes),
			13,
			FontWeights.Medium,
			"TextPrimaryBrush",
			true);
		sizeTxt.VerticalAlignment = VerticalAlignment.Center;
		sizeTxt.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(sizeTxt, 2);
		g.Children.Add(sizeTxt);

		Button reviewBtn = UiKit.MakeGhostButton("Review", "chevron-right", delegate
		{
			SelectItem(item);
			ShowStep(4);
		});
		reviewBtn.Height = 30;
		SetColumn(reviewBtn, 3);
		g.Children.Add(reviewBtn);

		row.Child = g;
		row.MouseLeftButtonUp += delegate
		{
			SelectItem(item);
			ShowStep(4);
		};
		row.KeyDown += delegate(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Enter || e.Key == Key.Space)
			{
				SelectItem(item);
				ShowStep(4);
				e.Handled = true;
			}
		};
		row.MouseEnter += delegate
		{
			if (!isSelected)
				row.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
		};
		row.MouseLeave += delegate
		{
			if (isSelected)
				row.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
			else
				row.Background = Brushes.Transparent;
		};

		return row;
	}

	// =========================================================================
	// STEP 5 — Review an item
	// =========================================================================
	private UIElement BuildStep5Review()
	{
		if (_selectedItem == null)
		{
			return UiKit.MakeEmptyState(
				"folder",
				"Select an item to review",
				"Go back to Findings and pick a folder or file group to inspect its exact path and options.",
				"Back to findings",
				delegate { ShowStep(3); });
		}

		FindingItem item = _selectedItem;
		bool realEligible = false;
		if (!_isDemoMode && item.IsEligibleCandidate && !item.IsProtected && item.IsDirectory)
			realEligible = AppServices.CheckCleanupEligibility(item.FullPath, item.PolicyKind);

		bool recycleAllowed = _isDemoMode
			? (item.IsEligibleCandidate && !item.IsProtected && !item.IsHardLinkOnly)
			: realEligible;

		string disabledReason = item.IneligibleReason;
		if (!recycleAllowed && string.IsNullOrEmpty(disabledReason))
		{
			if (item.IsHardLinkOnly)
				disabledReason = "Hard-linked files share disk space and cannot be recycled here to free space.";
			else if (item.IsProtected)
				disabledReason = "Protected folders and virtual disks are blocked from cleanup in Storage Watch.";
			else if (!item.IsDirectory)
				disabledReason = "Individual files and duplicate groups are reviewed read-only inside Storage Watch.";
			else if (!item.IsEligibleCandidate)
				disabledReason = "Only verified node_modules, target, and .next folders with a project manifest are eligible.";
			else if (!_isDemoMode && !realEligible)
				disabledReason = "This path is outside your configured cleanup-roots.txt allow-list or is a linked folder.";
		}

		StackPanel stack = new StackPanel();
		stack.MaxWidth = 880;
		stack.HorizontalAlignment = HorizontalAlignment.Left;

		// Top item card
		StackPanel cardBody = new StackPanel();

		// Title & badges
		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border iconBadge = new Border();
		iconBadge.Width = 44;
		iconBadge.Height = 44;
		iconBadge.CornerRadius = new CornerRadius(12);
		iconBadge.Margin = new Thickness(0, 0, 14, 0);
		iconBadge.SetResourceReference(Border.BackgroundProperty, item.IsProtected ? "CriticalBgBrush" : "BrandPowderBlueBrush");
		FrameworkElement ic = IconLibrary.CreateIconElement(
			item.IsProtected ? "lock" : (item.IsDirectory ? "folder" : "file"),
			20,
			item.IsProtected ? "CriticalFgBrush" : "BrandCardInkBrush",
			1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconBadge.Child = ic;
		SetColumn(iconBadge, 0);
		top.Children.Add(iconBadge);

		StackPanel headCol = new StackPanel();
		headCol.VerticalAlignment = VerticalAlignment.Center;
		TextBlock nameTxt = UiKit.MakeText(item.Name, 20, FontWeights.SemiBold, "TextPrimaryBrush", false);
		nameTxt.TextWrapping = TextWrapping.Wrap;
		headCol.Children.Add(nameTxt);

		WrapPanel badges = new WrapPanel();
		badges.Margin = new Thickness(0, 6, 0, 0);
		Border clsBadge = UiKit.MakeStatusBadge(item.ClassificationLabel, item.RiskTone);
		clsBadge.Margin = new Thickness(0, 0, 6, 4);
		badges.Children.Add(clsBadge);
		if (!string.IsNullOrEmpty(item.Ecosystem))
		{
			Border ecoBadge = UiKit.MakeStatusBadge(item.Ecosystem, "neutral");
			ecoBadge.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(ecoBadge);
		}
		if (recycleAllowed)
		{
			Border eligBadge = UiKit.MakeStatusBadge(_isDemoMode ? "Simulated eligible" : "Eligible for Recycle Bin", "success");
			eligBadge.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(eligBadge);
		}
		else
		{
			Border roBadge = UiKit.MakeStatusBadge("Read-only review", "neutral");
			roBadge.Margin = new Thickness(0, 0, 6, 4);
			badges.Children.Add(roBadge);
		}
		headCol.Children.Add(badges);
		SetColumn(headCol, 1);
		top.Children.Add(headCol);
		cardBody.Children.Add(top);

		// Demo Mode notice
		if (_isDemoMode)
		{
			Border demoStrip = new Border();
			demoStrip.CornerRadius = new CornerRadius(10);
			demoStrip.Padding = new Thickness(12, 9, 12, 9);
			demoStrip.Margin = new Thickness(0, 14, 0, 0);
			demoStrip.SetResourceReference(Border.BackgroundProperty, "BrandButterYellowBrush");
			TextBlock demoTxt = UiKit.MakeText(
				"Demo Mode active — Explorer launch and real Recycle Bin actions are blocked. Cleanup here is simulated only.",
				12.5,
				FontWeights.Medium,
				"BrandCardInkBrush",
				false);
			demoTxt.TextWrapping = TextWrapping.Wrap;
			demoStrip.Child = demoTxt;
			cardBody.Children.Add(demoStrip);
		}

		// Exact full path box
		Border pathBox = new Border();
		pathBox.CornerRadius = new CornerRadius(10);
		pathBox.BorderThickness = new Thickness(1);
		pathBox.Padding = new Thickness(14, 10, 10, 10);
		pathBox.Margin = new Thickness(0, 16, 0, 14);
		pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		pathBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid pg = new Grid();
		pg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		pg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel pathCol = new StackPanel();
		pathCol.Children.Add(UiKit.MakeText("EXACT FULL PATH", 10.5, FontWeights.SemiBold, "TextMutedBrush", false));
		TextBlock pathVal = UiKit.MakeText(item.FullPath, 12.5, FontWeights.Normal, "TextPrimaryBrush", true);
		pathVal.TextWrapping = TextWrapping.Wrap;
		pathVal.Margin = new Thickness(0, 4, 0, 0);
		pathCol.Children.Add(pathVal);
		SetColumn(pathCol, 0);
		pg.Children.Add(pathCol);

		Button copyPathInline = UiKit.MakeIconButton("copy", "Copy exact path", delegate
		{
			AppServices.CopyToClipboard(item.FullPath);
			RaiseToast("Path copied to clipboard.", "success");
		});
		copyPathInline.VerticalAlignment = VerticalAlignment.Center;
		copyPathInline.Margin = new Thickness(10, 0, 0, 0);
		SetColumn(copyPathInline, 1);
		pg.Children.Add(copyPathInline);
		pathBox.Child = pg;
		cardBody.Children.Add(pathBox);

		// 3-column metrics
		Grid metrics = new Grid();
		metrics.Margin = new Thickness(0, 0, 0, 16);
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border m1 = MakeMetaCell("Measured size", Analysis.Format(item.SizeBytes), true);
		m1.Margin = new Thickness(0, 0, 6, 0);
		SetColumn(m1, 0);
		metrics.Children.Add(m1);

		Border m2 = MakeMetaCell("Classification", item.ClassificationLabel, false);
		m2.Margin = new Thickness(3, 0, 3, 0);
		SetColumn(m2, 1);
		metrics.Children.Add(m2);

		string internetText = item.RequiresInternet ? "Yes — re-download needed" : "No — local / offline";
		Border m3 = MakeMetaCell("Internet required", internetText, false);
		m3.Margin = new Thickness(6, 0, 0, 0);
		SetColumn(m3, 2);
		metrics.Children.Add(m3);
		cardBody.Children.Add(metrics);

		// Detailed explanation table
		Border detailCard = new Border();
		detailCard.CornerRadius = new CornerRadius(12);
		detailCard.BorderThickness = new Thickness(1);
		detailCard.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		detailCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel detailRows = new StackPanel();
		AddDetailRow(detailRows, "Why it exists", ValueOrDash(item.WhyExists), false, false);
		AddDetailRow(detailRows, "Removal impact", ValueOrDash(item.RemovalImpact), false, true);
		AddDetailRow(detailRows, "Recovery requirements", ValueOrDash(item.RecoveryRequirements), false, true);
		if (!string.IsNullOrEmpty(item.OfficialHint))
			AddDetailRow(detailRows, "Official cleanup hint", item.OfficialHint, true, true);
		detailCard.Child = detailRows;
		cardBody.Children.Add(detailCard);

		// Warning strip
		if (!string.IsNullOrEmpty(item.WarningNote))
		{
			Border warn = new Border();
			warn.CornerRadius = new CornerRadius(10);
			warn.Padding = new Thickness(12, 10, 12, 10);
			warn.Margin = new Thickness(0, 14, 0, 0);
			warn.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");

			Grid wg = new Grid();
			wg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			wg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			FrameworkElement wi = IconLibrary.CreateIconElement("alert-triangle", 15, "WarningFgBrush", 1.8);
			wi.VerticalAlignment = VerticalAlignment.Top;
			wi.Margin = new Thickness(0, 2, 9, 0);
			SetColumn(wi, 0);
			wg.Children.Add(wi);
			TextBlock wt = UiKit.MakeText(item.WarningNote, 12.5, FontWeights.Normal, "WarningFgBrush", false);
			wt.TextWrapping = TextWrapping.Wrap;
			SetColumn(wt, 1);
			wg.Children.Add(wt);
			warn.Child = wg;
			cardBody.Children.Add(warn);
		}

		// Explicit human-readable disabled reason when Recycle Bin is unavailable
		if (!recycleAllowed && !string.IsNullOrEmpty(disabledReason))
		{
			Border reasonBox = new Border();
			reasonBox.CornerRadius = new CornerRadius(10);
			reasonBox.BorderThickness = new Thickness(1);
			reasonBox.Padding = new Thickness(12, 10, 12, 10);
			reasonBox.Margin = new Thickness(0, 12, 0, 0);
			reasonBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			reasonBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

			Grid rg = new Grid();
			rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			FrameworkElement li = IconLibrary.CreateIconElement("shield-check", 15, "TextMutedBrush", 1.8);
			li.VerticalAlignment = VerticalAlignment.Top;
			li.Margin = new Thickness(0, 2, 9, 0);
			SetColumn(li, 0);
			rg.Children.Add(li);
			TextBlock rt = UiKit.MakeText("Why Send to Recycle Bin is disabled: " + disabledReason, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
			rt.TextWrapping = TextWrapping.Wrap;
			SetColumn(rt, 1);
			rg.Children.Add(rt);
			reasonBox.Child = rg;
			cardBody.Children.Add(reasonBox);
		}

		// Allowed actions row
		WrapPanel actions = new WrapPanel();
		actions.Margin = new Thickness(0, 20, 0, 0);

		Button openBtn = UiKit.MakeSecondaryButton("Open folder", "folder-open", delegate
		{
			if (_isDemoMode)
			{
				RaiseToast("Open folder is disabled in Demo Mode — sample paths do not exist on disk.", "info");
				return;
			}
			AppServices.RevealInExplorer(item.FullPath);
		});
		openBtn.Margin = new Thickness(0, 0, 8, 8);
		actions.Children.Add(openBtn);

		Button analyzeBtn = UiKit.MakeSecondaryButton("Analyze further", "search", delegate
		{
			if (_isDemoMode)
			{
				RaiseToast("Analyze further is simulated in Demo Mode. Switch to live mode to scan real folders.", "info");
				return;
			}
			if (AnalyzeFolderRequested != null)
				AnalyzeFolderRequested(item.FullPath);
		});
		analyzeBtn.Margin = new Thickness(0, 0, 8, 8);
		actions.Children.Add(analyzeBtn);

		Button copyBtn = UiKit.MakeSecondaryButton("Copy path", "copy", delegate
		{
			AppServices.CopyToClipboard(item.FullPath);
			RaiseToast("Exact path copied to clipboard.", "success");
		});
		copyBtn.Margin = new Thickness(0, 0, 8, 8);
		actions.Children.Add(copyBtn);

		Button hintBtn = UiKit.MakeSecondaryButton("Official cleanup hint", "info", delegate
		{
			if (!string.IsNullOrEmpty(item.OfficialHint))
			{
				AppServices.CopyToClipboard(item.OfficialHint);
				RaiseToast("Official hint copied: " + item.OfficialHint, "info");
			}
			else
			{
				RaiseToast("No official CLI cleanup command applies to this folder.", "info");
			}
		});
		hintBtn.IsEnabled = !string.IsNullOrEmpty(item.OfficialHint);
		hintBtn.Margin = new Thickness(0, 0, 8, 8);
		actions.Children.Add(hintBtn);

		string recycleLabel = _isDemoMode ? "Send to Recycle Bin (simulated)..." : "Send to Recycle Bin...";
		Button recycleBtn = UiKit.MakeDangerButton(recycleLabel, "trash-2", delegate
		{
			ExecuteCleanupFlow(item);
		});
		recycleBtn.IsEnabled = recycleAllowed;
		recycleBtn.ToolTip = recycleAllowed
			? "Opens a confirmation dialog defaulting to Cancel."
			: disabledReason;
		recycleBtn.Margin = new Thickness(0, 0, 0, 8);
		actions.Children.Add(recycleBtn);

		cardBody.Children.Add(actions);

		stack.Children.Add(UiKit.MakeSectionCard(cardBody, new Thickness(24)));
		return stack;
	}

	// =========================================================================
	// STEP 6 — Confirmation and results
	// =========================================================================
	private void ExecuteCleanupFlow(FindingItem item)
	{
		if (item == null)
			return;

		CleanupDialogRequest req = BuildDialogRequest(item);
		ActionResultState result = new ActionResultState();
		result.HasAttempted = true;
		result.AffectedPath = item.FullPath;
		bool effectiveDemo = _isDemoMode || AppExecutionContext.IsSampleMode;
		result.WasSimulated = effectiveDemo;

		if (effectiveDemo)
		{
			bool simulated = CleanupConfirmationDialog.ShowSimulatedConfirmation(_owner, req);
			if (!simulated)
			{
				result.WasCancelled = true;
				result.Succeeded = false;
				result.StatusTone = "info";
				result.Headline = "Cancelled — nothing was changed";
				result.Explanation = "You closed or cancelled the simulated confirmation dialog.";
				result.RestoreGuidance = "No restoration is needed because nothing was moved.";
			}
			else
			{
				result.Succeeded = true;
				result.StatusTone = "yellow";
				result.Headline = "Simulated action complete — no files were moved";
				result.Explanation = "Demo Mode verified the confirmation step safely without touching your filesystem or Recycle Bin.";
				result.RestoreGuidance = "In live mode, eligible folders go to the Windows Recycle Bin and can be restored from there until emptied.";
			}
			result.MeasuredFreeSpaceText = FormatDemoFreeSpace(item.DriveRoot);
			_actionResult = result;
			ShowStep(5);
			return;
		}

		// Real mode: ALWAYS gate through Policy.Request (checks allowed -> confirm -> allowed again -> recycle)
		bool allowedBefore = false;
		bool confirmedReal = false;
		bool allowedAfter = false;
		bool recycled = false;
		bool recycleCancelled = false;
		string failureMsg = string.Empty;

		try
		{
			Policy.Request(
				delegate
				{
					bool ok = AppServices.CheckCleanupEligibility(item.FullPath, item.PolicyKind);
					if (!allowedBefore)
						allowedBefore = ok;
					else
						allowedAfter = ok;
					return ok;
				},
				delegate
				{
					confirmedReal = CleanupConfirmationDialog.ShowConfirmation(_owner, req);
					return confirmedReal;
				},
				delegate
				{
					AppServices.RecycleDirectory(item.FullPath);
					recycled = !Directory.Exists(item.FullPath);
				});
		}
		catch (OperationCanceledException)
		{
			recycleCancelled = true;
			recycled = false;
		}
		catch (Exception ex)
		{
			failureMsg = ex.Message;
		}

		if (!allowedBefore)
		{
			result.WasBlocked = true;
			result.StatusTone = "warning";
			result.Headline = "Blocked by safety policy";
			result.Explanation = "This folder is not currently eligible under cleanup-roots.txt or safety rules.";
			result.RestoreGuidance = "No files were moved.";
		}
		else if (!confirmedReal)
		{
			result.WasCancelled = true;
			result.StatusTone = "info";
			result.Headline = "Cancelled — nothing was changed";
			result.Explanation = "You cancelled the Recycle Bin confirmation dialog.";
			result.RestoreGuidance = "No restoration is needed.";
		}
		else if (!allowedAfter)
		{
			result.WasBlocked = true;
			result.StatusTone = "warning";
			result.Headline = "Blocked before recycling";
			result.Explanation = "The folder changed eligibility while the dialog was open, so Storage Watch stopped safely.";
			result.RestoreGuidance = "No files were moved.";
		}
		else if (recycleCancelled)
		{
			result.WasCancelled = true;
			result.StatusTone = "info";
			result.Headline = "Cancelled — nothing was changed";
			result.Explanation = "You cancelled the Windows Recycle Bin prompt. The folder is still on disk.";
			result.RestoreGuidance = "No restoration is needed.";
		}
		else if (recycled)
		{
			result.Succeeded = true;
			result.StatusTone = "success";
			result.Headline = "Sent to the Recycle Bin";
			result.Explanation = "The folder was passed to Windows Recycle Bin. Measured free space changes once the Recycle Bin is emptied.";
			result.RestoreGuidance = "Open the Windows Recycle Bin, right-click the folder, and choose Restore to put it back in its original location.";
			if (CleanupCompleted != null)
				CleanupCompleted();
		}
		else
		{
			result.StatusTone = "critical";
			result.Headline = "Recycle action did not complete";
			result.Explanation = string.IsNullOrEmpty(failureMsg) ? "Windows did not finish moving this folder." : failureMsg;
			result.RestoreGuidance = "Check if any files are open in another app or review the folder in File Explorer.";
		}

		result.MeasuredFreeSpaceText = MeasureLiveFreeSpaceText(item.DriveRoot);
		_actionResult = result;
		ShowStep(5);
	}

	private UIElement BuildStep6ConfirmationAndResults()
	{
		StackPanel stack = new StackPanel();
		stack.MaxWidth = 760;
		stack.HorizontalAlignment = HorizontalAlignment.Left;

		// Pre-confirmation summary state (before user invokes modal dialog)
		if (_actionResult == null)
		{
			FindingItem item = _selectedItem;
			if (item == null)
			{
				return UiKit.MakeEmptyState(
					"shield-check",
					"Nothing selected yet",
					"Pick a finding in Step 4 and review it before confirming any action.",
					"Go to findings",
					delegate { ShowStep(3); });
			}

			bool canConfirm = _isDemoMode
				? (item.IsEligibleCandidate && !item.IsProtected && !item.IsHardLinkOnly)
				: (item.IsEligibleCandidate && !item.IsProtected && item.IsDirectory && AppServices.CheckCleanupEligibility(item.FullPath, item.PolicyKind));

			StackPanel body = new StackPanel();
			body.Children.Add(UiKit.MakeText("Ready to confirm?", 20, FontWeights.SemiBold, "TextPrimaryBrush", false));
			TextBlock sub = UiKit.MakeText(
				_isDemoMode
					? "Preview the safe confirmation dialog using this isolated sample item. No real files will be touched."
					: "The confirmation dialog always defaults to Cancel and re-checks safety eligibility before moving anything.",
				13,
				FontWeights.Normal,
				"TextMutedBrush",
				false);
			sub.TextWrapping = TextWrapping.Wrap;
			sub.Margin = new Thickness(0, 4, 0, 16);
			body.Children.Add(sub);

			Border pathCard = MakeMetaCell("Selected path", item.FullPath, true);
			pathCard.Margin = new Thickness(0, 0, 0, 14);
			body.Children.Add(pathCard);

			Grid meta = new Grid();
			meta.Margin = new Thickness(0, 0, 0, 18);
			meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

			Border sz = MakeMetaCell("Measured size", Analysis.Format(item.SizeBytes), true);
			sz.Margin = new Thickness(0, 0, 6, 0);
			SetColumn(sz, 0);
			meta.Children.Add(sz);

			string liveFree = _isDemoMode ? FormatDemoFreeSpace(item.DriveRoot) : MeasureLiveFreeSpaceText(item.DriveRoot);
			Border fr = MakeMetaCell("Current measured free space", liveFree, true);
			fr.Margin = new Thickness(6, 0, 0, 0);
			SetColumn(fr, 1);
			meta.Children.Add(fr);
			body.Children.Add(meta);

			WrapPanel btns = new WrapPanel();
			Button confirmBtn = UiKit.MakeDangerButton(
				_isDemoMode ? "Open simulated confirmation..." : "Open confirmation dialog...",
				"shield-check",
				delegate { ExecuteCleanupFlow(item); });
			confirmBtn.IsEnabled = canConfirm;
			confirmBtn.Margin = new Thickness(0, 0, 10, 8);
			btns.Children.Add(confirmBtn);

			Button rescanBtn = UiKit.MakeSecondaryButton("Rescan", "refresh-cw", delegate { StartAnalysis(); });
			rescanBtn.Margin = new Thickness(0, 0, 10, 8);
			btns.Children.Add(rescanBtn);
			body.Children.Add(btns);

			if (!canConfirm)
			{
				TextBlock blockedTxt = UiKit.MakeText(
					"This item is read-only and cannot be sent to the Recycle Bin from Storage Watch.",
					12.5,
					FontWeights.Normal,
					"TextMutedBrush",
					false);
				blockedTxt.Margin = new Thickness(0, 8, 0, 0);
				body.Children.Add(blockedTxt);
			}

			stack.Children.Add(UiKit.MakeSectionCard(body, new Thickness(24)));
			return stack;
		}

		// Post-action calm summary card
		ActionResultState res = _actionResult;
		StackPanel summary = new StackPanel();

		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		string icName = res.Succeeded ? "check-circle-2" : (res.WasCancelled ? "info" : "alert-triangle");
		string icBg = res.StatusTone == "success" ? "SuccessBgBrush"
			: (res.StatusTone == "yellow" ? "BrandButterYellowBrush"
			: (res.StatusTone == "critical" ? "CriticalBgBrush"
			: (res.StatusTone == "warning" ? "WarningBgBrush" : "InfoBgBrush")));
		string icFg = res.StatusTone == "success" ? "SuccessFgBrush"
			: (res.StatusTone == "yellow" ? "BrandCardInkBrush"
			: (res.StatusTone == "critical" ? "CriticalFgBrush"
			: (res.StatusTone == "warning" ? "WarningFgBrush" : "InfoFgBrush")));

		Border badge = new Border();
		badge.Width = 44;
		badge.Height = 44;
		badge.CornerRadius = new CornerRadius(22);
		badge.Margin = new Thickness(0, 0, 14, 0);
		badge.SetResourceReference(Border.BackgroundProperty, icBg);
		FrameworkElement ic = IconLibrary.CreateIconElement(icName, 21, icFg, 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		badge.Child = ic;
		SetColumn(badge, 0);
		top.Children.Add(badge);

		StackPanel hCol = new StackPanel();
		hCol.VerticalAlignment = VerticalAlignment.Center;
		hCol.Children.Add(UiKit.MakeText(res.Headline, 19, FontWeights.SemiBold, "TextPrimaryBrush", false));
		TextBlock exp = UiKit.MakeText(res.Explanation, 13, FontWeights.Normal, "TextMutedBrush", false);
		exp.TextWrapping = TextWrapping.Wrap;
		exp.Margin = new Thickness(0, 3, 0, 0);
		hCol.Children.Add(exp);
		SetColumn(hCol, 1);
		top.Children.Add(hCol);
		summary.Children.Add(top);

		Border detailBox = new Border();
		detailBox.CornerRadius = new CornerRadius(12);
		detailBox.BorderThickness = new Thickness(1);
		detailBox.Margin = new Thickness(0, 20, 0, 18);
		detailBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		detailBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel rows = new StackPanel();
		AddDetailRow(rows, "Affected path", ValueOrDash(res.AffectedPath), true, false);
		string statusLabel = res.WasSimulated
			? (res.Succeeded ? "Simulated — no real change" : "Cancelled (simulated)")
			: (res.Succeeded ? "Yes — sent to Recycle Bin" : "No");
		AddDetailRow(rows, "Recycling succeeded", statusLabel, false, true);
		AddDetailRow(rows, "How to restore", ValueOrDash(res.RestoreGuidance), false, true);
		AddDetailRow(rows, "Measured free space", ValueOrDash(res.MeasuredFreeSpaceText), true, true);
		detailBox.Child = rows;
		summary.Children.Add(detailBox);

		WrapPanel footBtns = new WrapPanel();
		Button rescan = UiKit.MakeSecondaryButton("Rescan", "refresh-cw", delegate { StartAnalysis(); });
		rescan.Margin = new Thickness(0, 0, 10, 8);
		footBtns.Children.Add(rescan);

		Button backOverview = UiKit.MakePrimaryButton("Back to overview", "layout-grid", delegate
		{
			RaiseNavigate("Overview");
			RaiseClosed();
		});
		backOverview.Margin = new Thickness(0, 0, 0, 8);
		footBtns.Children.Add(backOverview);
		summary.Children.Add(footBtns);

		stack.Children.Add(UiKit.MakeSectionCard(summary, new Thickness(24)));
		return stack;
	}

	private CleanupDialogRequest BuildDialogRequest(FindingItem item)
	{
		CleanupDialogRequest req = new CleanupDialogRequest();
		req.FullPath = item.FullPath;
		req.MeasuredSizeText = Analysis.Format(item.SizeBytes);
		req.MeasuredTimestampText = (_report != null && _report.LastScanUtc.HasValue)
			? _report.LastScanUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
			: "Unknown";
		req.ItemCountText = item.ItemCount > 0 ? item.ItemCount.ToString("N0", CultureInfo.InvariantCulture) : "\u2014";
		req.Classification = item.ClassificationLabel;
		req.Ecosystem = item.Ecosystem;
		req.Impact = item.RemovalImpact;
		req.Restoration = item.RecoveryRequirements;
		req.RequiresInternet = item.RequiresInternet;
		const string permanentDeleteWarning = "If Windows offers permanent deletion instead of Recycle Bin, choose Cancel to keep your files.";
		req.WarningNote = string.IsNullOrEmpty(item.WarningNote)
			? permanentDeleteWarning
			: (item.WarningNote + " " + permanentDeleteWarning);
		req.IsSimulatedTutorialExample = _isDemoMode;
		return req;
	}

	private string MeasureLiveFreeSpaceText(string driveRoot)
	{
		if (string.IsNullOrEmpty(driveRoot))
			return "Unavailable";
		try
		{
			DriveInfo di = new DriveInfo(driveRoot.TrimEnd('\\') + "\\");
			if (!di.IsReady)
				return driveRoot + " unavailable";
			double pct = di.TotalSize > 0 ? (di.AvailableFreeSpace * 100.0 / di.TotalSize) : 0.0;
			return string.Format(
				CultureInfo.InvariantCulture,
				"{0} free on {1} ({2:F1}%)",
				AppServices.FormatGiB(di.AvailableFreeSpace),
				driveRoot.TrimEnd('\\'),
				pct);
		}
		catch
		{
			return "Could not measure live free space";
		}
	}

	private string FormatDemoFreeSpace(string driveRoot)
	{
		for (int i = 0; i < _drives.Count; i++)
		{
			if (string.Equals(_drives[i].Root, driveRoot, StringComparison.OrdinalIgnoreCase))
			{
				return string.Format(
					CultureInfo.InvariantCulture,
					"{0} free on {1} ({2:F1}%) \u2014 Demo sample (unchanged)",
					AppServices.FormatGiB(_drives[i].FreeBytes),
					_drives[i].Root,
					_drives[i].FreePercent);
			}
		}
		return "Demo sample (unchanged)";
	}

	// =========================================================================
	// Data builders & deduplication helpers
	// =========================================================================
	private void PopulateFindingsFromReport(ReportDataset report)
	{
		_findings = BuildFindingsFromReportInternal(report, _selectedFocus, GetSelectedLocationPath());
	}

	private static bool RowMatchesRoot(ReportFolderRow row, string filterRoot)
	{
		if (string.IsNullOrEmpty(filterRoot))
			return true;
		bool match = string.Equals(row.Path.TrimEnd('\\'), filterRoot, StringComparison.OrdinalIgnoreCase)
			|| Policy.Inside(row.Path, filterRoot);
		if (!match && filterRoot.Length == 2 && filterRoot[1] == ':')
			match = string.Equals(row.DriveRoot, filterRoot, StringComparison.OrdinalIgnoreCase);
		return match;
	}

	private static bool PathMatchesRoot(string fullPath, string driveRoot, string filterRoot)
	{
		if (string.IsNullOrEmpty(filterRoot))
			return true;
		if (string.IsNullOrEmpty(fullPath))
			return false;
		bool match = string.Equals(fullPath.TrimEnd('\\'), filterRoot, StringComparison.OrdinalIgnoreCase)
			|| Policy.Inside(fullPath, filterRoot);
		if (!match && filterRoot.Length == 2 && filterRoot[1] == ':')
			match = string.Equals(driveRoot, filterRoot, StringComparison.OrdinalIgnoreCase);
		return match;
	}

	private List<FindingItem> BuildFindingsFromReportInternal(ReportDataset report, FocusMode mode, string locationPath)
	{
		List<FindingItem> items = new List<FindingItem>();
		if (report == null)
			return items;

		string filterRoot = string.IsNullOrEmpty(locationPath) ? string.Empty : locationPath.TrimEnd('\\');
		for (int i = 0; i < report.Rows.Count; i++)
		{
			ReportFolderRow row = report.Rows[i];
			if (row == null || row.Removed || string.IsNullOrEmpty(row.Path))
				continue;

			if (!RowMatchesRoot(row, filterRoot))
				continue;

			FindingItem fi = MapReportRowToFinding(row);
			if (mode == FocusMode.DeveloperFiles && fi.Category != FindingCategory.GeneratedProjectFiles && fi.Category != FindingCategory.AppManagedStorage)
				continue;
			if (mode == FocusMode.AppManaged && fi.Category != FindingCategory.AppManagedStorage && fi.Category != FindingCategory.ProtectedOrUnknown)
				continue;
			if (mode == FocusMode.RecentlyGrowing && (!row.HasPrevious || row.DeltaBytes <= 0))
				continue;

			items.Add(fi);
		}

		// If a strict focus filter matched nothing on this drive/folder, fall back strictly within filterRoot (never leak other drives).
		if (items.Count == 0 && report.Rows.Count > 0 && mode != FocusMode.DuplicateFiles)
		{
			for (int i = 0; i < report.Rows.Count; i++)
			{
				ReportFolderRow row = report.Rows[i];
				if (row != null && !row.Removed && !string.IsNullOrEmpty(row.Path) && RowMatchesRoot(row, filterRoot))
					items.Add(MapReportRowToFinding(row));
			}
		}

		// Include sample duplicate entries in Demo Mode only when they belong to the selected scope.
		if (_isDemoMode && (mode == FocusMode.DuplicateFiles || mode == FocusMode.LargestItems))
		{
			DemoEnvironment demo = DemoDataProvider.Create();
			List<FindingItem> dupItems = BuildFindingsFromDuplicates(demo.Duplicates);
			for (int i = 0; i < dupItems.Count; i++)
			{
				if (PathMatchesRoot(dupItems[i].FullPath, dupItems[i].DriveRoot, filterRoot))
					items.Add(dupItems[i]);
			}
		}

		return items.OrderByDescending(f => f.SizeBytes).ToList();
	}

	private static FindingItem MapReportRowToFinding(ReportFolderRow row)
	{
		ArtifactInfo art = row.Artifact;
		ArtifactClass cls = art != null ? art.Classification : ArtifactClass.Unknown;

		FindingItem fi = new FindingItem();
		fi.Name = string.IsNullOrEmpty(row.Name) ? row.Path : row.Name;
		fi.FullPath = row.Path;
		fi.DriveRoot = row.DriveRoot;
		fi.PolicyKind = row.Kind;
		fi.Ecosystem = art != null ? art.Ecosystem : "General";
		fi.ClassificationLabel = DevIntel.FormatClass(cls);
		fi.SizeBytes = row.SizeBytes;
		fi.DeltaBytes = row.DeltaBytes;
		fi.HasDelta = row.HasPrevious;
		fi.ItemCount = 0;
		fi.IsDirectory = true;
		fi.RequiresInternet = art != null && art.RequiresInternetToRestore;
		fi.OfficialHint = art != null ? art.OfficialCleanupCommand : string.Empty;
		fi.WhyExists = art != null && !string.IsNullOrEmpty(art.WhyExists)
			? art.WhyExists
			: "Folder measured from your latest scan report.";
		fi.RemovalImpact = art != null && !string.IsNullOrEmpty(art.RemovalImpact)
			? art.RemovalImpact
			: "Review the contents before deciding whether to remove anything.";
		fi.RecoveryRequirements = fi.RequiresInternet
			? "Reinstall or re-download via the owning package manager if needed."
			: "Can be rebuilt locally or restored from the Recycle Bin before emptying.";
		fi.IsProtected = (cls == ArtifactClass.Protected);
		fi.IsEligibleCandidate = row.IsCleanupEligible && (row.Kind == "Node" || row.Kind == "Rust" || row.Kind == "Next.js");

		if (cls == ArtifactClass.Regenerable)
		{
			fi.Category = FindingCategory.GeneratedProjectFiles;
			fi.RiskTone = "sage";
		}
		else if (cls == ArtifactClass.PossiblyRegenerable || cls == ArtifactClass.SharedCache)
		{
			fi.Category = FindingCategory.GeneratedProjectFiles;
			fi.RiskTone = "yellow";
			if (cls == ArtifactClass.SharedCache)
			{
				fi.WarningNote = "This cache is shared across multiple projects. Removing it may cause re-downloads.";
				fi.IneligibleReason = "Shared caches should be cleaned with the tool's official command instead of recycling.";
			}
		}
		else if (cls == ArtifactClass.ApplicationManaged)
		{
			fi.Category = FindingCategory.AppManagedStorage;
			fi.RiskTone = "yellow";
			fi.WarningNote = "Managed by an external application. Do not delete these files manually.";
			fi.IneligibleReason = "Application-managed storage must be managed inside its owning tool (such as Docker Desktop or WSL).";
		}
		else if (cls == ArtifactClass.Protected || cls == ArtifactClass.ReviewRequired)
		{
			fi.Category = FindingCategory.ProtectedOrUnknown;
			fi.RiskTone = (cls == ArtifactClass.Protected) ? "critical" : "warning";
			fi.WarningNote = "Keep this folder protected unless you know exactly what manages it.";
			fi.IneligibleReason = (cls == ArtifactClass.Protected)
				? "Protected OS, repository, database, or virtual-disk folders cannot be recycled."
				: "Review required — not eligible for guided recycling.";
		}
		else
		{
			fi.Category = FindingCategory.LargePersonalFolders;
			fi.RiskTone = "blue";
			fi.IneligibleReason = "Personal folders are shown for review only. Use File Explorer to manage personal files.";
		}

		if (fi.IsEligibleCandidate && string.IsNullOrEmpty(fi.IneligibleReason) && fi.RequiresInternet)
			fi.WarningNote = "Reinstalling these dependencies later requires an internet connection or local cache.";

		return fi;
	}

	private static List<FindingItem> BuildFindingsFromAnalysis(Analysis analysis)
	{
		List<FindingItem> items = new List<FindingItem>();
		if (analysis == null)
			return items;

		foreach (Analysis.Bucket b in analysis.Children.Values)
		{
			if (b.Name == Analysis.Direct || b.Logical <= 0)
				continue;

			string name = Path.GetFileName(b.Name.TrimEnd('\\'));
			ArtifactInfo art = DevIntel.Classify(b.Name, name, AppServices.SafeParent(b.Name));
			ReportFolderRow pseudo = new ReportFolderRow();
			pseudo.Path = b.Name;
			pseudo.Name = string.IsNullOrEmpty(name) ? b.Name : name;
			pseudo.Kind = art != null ? art.Kind : "Folder";
			pseudo.SizeBytes = b.Allocated > 0 ? b.Allocated : b.Logical;
			pseudo.DriveRoot = b.Name.Length >= 2 && b.Name[1] == ':' ? b.Name.Substring(0, 2) : string.Empty;
			pseudo.Artifact = art;
			pseudo.IsCleanupEligible = AppServices.CheckCleanupEligibility(b.Name, pseudo.Kind);

			FindingItem fi = MapReportRowToFinding(pseudo);
			fi.ItemCount = (int)Math.Min(int.MaxValue, b.Files);
			items.Add(fi);
		}

		return items.OrderByDescending(f => f.SizeBytes).Take(30).ToList();
	}

	private static List<FindingItem> BuildFindingsFromDuplicates(DuplicateReport report)
	{
		List<FindingItem> items = new List<FindingItem>();
		if (report == null)
			return items;

		for (int i = 0; i < report.Groups.Count; i++)
		{
			DuplicateGroup g = report.Groups[i];
			if (g == null || g.Entries.Count == 0)
				continue;

			bool hardLinkOnly = (g.DistinctCopyCount <= 1 && g.HardLinkPathCount > 0);
			string firstPath = g.Entries[0].Path;
			string fileName = Path.GetFileName(firstPath);

			FindingItem fi = new FindingItem();
			fi.Name = string.IsNullOrEmpty(fileName) ? "Duplicate group" : fileName;
			fi.FullPath = firstPath;
			fi.DriveRoot = firstPath.Length >= 2 && firstPath[1] == ':' ? firstPath.Substring(0, 2) : string.Empty;
			fi.PolicyKind = "Duplicate";
			fi.Ecosystem = "Files";
			fi.Category = FindingCategory.DuplicateFiles;
			fi.SizeBytes = hardLinkOnly ? 0 : g.ReclaimableEstimate;
			fi.ItemCount = g.Entries.Count;
			fi.IsHardLinkOnly = hardLinkOnly;
			fi.IsDirectory = false;
			fi.IsEligibleCandidate = false;
			fi.ClassificationLabel = hardLinkOnly ? "Hard link shared" : (g.DistinctCopyCount + " identical copies");
			fi.RiskTone = hardLinkOnly ? "neutral" : "lavender";
			fi.WhyExists = hardLinkOnly
				? "Multiple paths point to the exact same physical file on disk via hard links."
				: "These files have identical SHA-256 content across separate locations.";
			fi.RemovalImpact = hardLinkOnly
				? "Deleting one path does not free any disk space because another link still points to the same data."
				: "Review every path carefully before removing extra copies in File Explorer.";
			fi.RecoveryRequirements = "Keep at least one verified copy before removing duplicates.";
			fi.WarningNote = hardLinkOnly
				? "Hard links share disk blocks — 0 B reclaimable."
				: "Storage Watch keeps duplicate deletion manual in File Explorer so you choose which copy to keep.";
			fi.IneligibleReason = "Duplicate groups are read-only here; open the folder to decide which copy to keep.";
			items.Add(fi);
		}

		return items;
	}

	// Never double-counts overlapping parent/child folders!
	private static long ComputeDeduplicatedTotal(IList<FindingItem> items, out bool hadOverlap)
	{
		hadOverlap = false;
		if (items == null || items.Count == 0)
			return 0;

		List<FindingItem> sorted = items
			.Where(x => x != null && !string.IsNullOrEmpty(x.FullPath))
			.OrderBy(x => x.FullPath.Length)
			.ToList();

		List<string> countedRoots = new List<string>();
		long total = 0;

		for (int i = 0; i < sorted.Count; i++)
		{
			FindingItem current = sorted[i];
			bool isChild = false;
			for (int j = 0; j < countedRoots.Count; j++)
			{
				if (current.Category != FindingCategory.DuplicateFiles && Policy.Inside(current.FullPath, countedRoots[j]))
				{
					isChild = true;
					hadOverlap = true;
					break;
				}
			}
			if (!isChild)
			{
				total += current.SizeBytes;
				if (current.IsDirectory)
					countedRoots.Add(current.FullPath);
			}
		}

		return total;
	}

	private static FindingItem PickPreferredReviewItem(IList<FindingItem> items)
	{
		if (items == null || items.Count == 0)
			return null;
		for (int i = 0; i < items.Count; i++)
		{
			if (items[i].IsEligibleCandidate && !items[i].IsProtected)
				return items[i];
		}
		return items[0];
	}

	private DriveMetric GetRecommendedDrive()
	{
		DriveMetric best = null;
		for (int i = 0; i < _drives.Count; i++)
		{
			DriveMetric dm = _drives[i];
			if (dm == null || !dm.Ready)
				continue;
			if (best == null || dm.FreePercent < best.FreePercent)
				best = dm;
		}
		return best;
	}

	private bool HasSelectedLocation()
	{
		return !string.IsNullOrEmpty(_customFolderPath) || !string.IsNullOrEmpty(_selectedDriveRoot);
	}

	private string GetSelectedLocationPath()
	{
		if (!string.IsNullOrEmpty(_customFolderPath))
			return _customFolderPath;
		return _selectedDriveRoot;
	}

	private string GetSelectedLocationDisplay()
	{
		if (!string.IsNullOrEmpty(_customFolderPath))
			return _customFolderPath;
		for (int i = 0; i < _drives.Count; i++)
		{
			if (string.Equals(_drives[i].Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase))
				return (string.IsNullOrEmpty(_drives[i].Label) ? "Local Disk" : _drives[i].Label) + " (" + _drives[i].Root + ")";
		}
		return string.IsNullOrEmpty(_selectedDriveRoot) ? "No location selected" : _selectedDriveRoot;
	}

	private static FocusOption GetFocusOption(FocusMode mode)
	{
		for (int i = 0; i < FocusOptions.Length; i++)
		{
			if (FocusOptions[i].Mode == mode)
				return FocusOptions[i];
		}
		return FocusOptions[0];
	}

	private static void GetCategoryMeta(FindingCategory cat, out string title, out string description, out string iconName, out string badgeTone)
	{
		switch (cat)
		{
			case FindingCategory.GeneratedProjectFiles:
				title = "Generated project files";
				description = "Build outputs, installed dependencies, and caches that tools can rebuild.";
				iconName = "code-2";
				badgeTone = "sage";
				break;
			case FindingCategory.LargePersonalFolders:
				title = "Large personal folders";
				description = "Heavy user folders shown for calm manual review — never auto-deleted.";
				iconName = "folder";
				badgeTone = "blue";
				break;
			case FindingCategory.DuplicateFiles:
				title = "Duplicate files";
				description = "Identical files across locations. Hard links share space and reclaim 0 B.";
				iconName = "copy";
				badgeTone = "lavender";
				break;
			case FindingCategory.AppManagedStorage:
				title = "Application-managed storage";
				description = "Docker, WSL, and system-owned spaces managed inside their owning apps.";
				iconName = "layers";
				badgeTone = "yellow";
				break;
			default:
				title = "Protected or unknown";
				description = "Repository history, virtual disks, or unfamiliar folders kept read-only.";
				iconName = "lock";
				badgeTone = "critical";
				break;
		}
	}

	private static string GetFocusIconBgKey(string tone)
	{
		if (tone == "blue") return "BrandPowderBlueBrush";
		if (tone == "sage") return "BrandSoftSageBrush";
		if (tone == "yellow") return "BrandButterYellowBrush";
		if (tone == "lavender") return "BrandMistLavenderBrush";
		if (tone == "critical") return "CriticalBgBrush";
		return "SurfaceSecondaryBrush";
	}

	private static Border BuildRadioIndicator(bool selected)
	{
		Border outer = new Border();
		outer.Width = 20;
		outer.Height = 20;
		outer.CornerRadius = new CornerRadius(10);
		outer.BorderThickness = new Thickness(selected ? 2 : 1.5);
		outer.SetResourceReference(Border.BorderBrushProperty, selected ? "FocusRingBrush" : "BorderStrongBrush");
		outer.Background = Brushes.Transparent;

		if (selected)
		{
			Border dot = new Border();
			dot.Width = 10;
			dot.Height = 10;
			dot.CornerRadius = new CornerRadius(5);
			dot.HorizontalAlignment = HorizontalAlignment.Center;
			dot.VerticalAlignment = VerticalAlignment.Center;
			dot.SetResourceReference(Border.BackgroundProperty, "FocusRingBrush");
			outer.Child = dot;
		}
		return outer;
	}

	private static StackPanel BuildButtonLabel(string text, string iconName, string iconBrushKey)
	{
		StackPanel sp = new StackPanel();
		sp.Orientation = Orientation.Horizontal;
		sp.VerticalAlignment = VerticalAlignment.Center;
		sp.HorizontalAlignment = HorizontalAlignment.Center;
		FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 15, iconBrushKey, 1.8);
		ic.VerticalAlignment = VerticalAlignment.Center;
		sp.Children.Add(ic);
		TextBlock tb = new TextBlock();
		tb.Text = text ?? string.Empty;
		tb.VerticalAlignment = VerticalAlignment.Center;
		tb.Margin = new Thickness(8, 0, 0, 0);
		sp.Children.Add(tb);
		return sp;
	}

	private static Border MakeMetaCell(string label, string value, bool mono)
	{
		TextBlock ignored;
		return MakeMetaCellWithRef(label, value, mono, out ignored);
	}

	private static Border MakeMetaCellWithRef(string label, string value, bool mono, out TextBlock valueRef)
	{
		Border b = new Border();
		b.CornerRadius = new CornerRadius(10);
		b.Padding = new Thickness(12, 10, 12, 10);
		b.BorderThickness = new Thickness(1);
		b.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		b.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel sp = new StackPanel();
		sp.Children.Add(UiKit.MakeText(label, 11, FontWeights.Normal, "TextMutedBrush", false));
		TextBlock v = UiKit.MakeText(value ?? string.Empty, 13, FontWeights.Medium, "TextPrimaryBrush", mono);
		v.Margin = new Thickness(0, 3, 0, 0);
		v.TextWrapping = TextWrapping.Wrap;
		v.TextTrimming = TextTrimming.CharacterEllipsis;
		sp.Children.Add(v);
		b.Child = sp;
		valueRef = v;
		return b;
	}

	private static void AddDetailRow(StackPanel container, string label, string value, bool mono, bool withTopDivider)
	{
		if (withTopDivider)
		{
			Border sep = new Border();
			sep.Height = 1;
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			container.Children.Add(sep);
		}

		Grid row = new Grid();
		row.Margin = new Thickness(14, 10, 14, 10);
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		TextBlock lbl = UiKit.MakeText(label, 12, FontWeights.Medium, "TextMutedBrush", false);
		lbl.VerticalAlignment = VerticalAlignment.Top;
		SetColumn(lbl, 0);
		row.Children.Add(lbl);

		TextBlock val = UiKit.MakeText(value, 12.5, FontWeights.Normal, "TextPrimaryBrush", mono);
		val.TextWrapping = TextWrapping.Wrap;
		val.VerticalAlignment = VerticalAlignment.Top;
		SetColumn(val, 1);
		row.Children.Add(val);

		container.Children.Add(row);
	}

	private static string ValueOrDash(string s)
	{
		return string.IsNullOrEmpty(s) ? "\u2014" : s;
	}

	private void RaiseClosed()
	{
		Action h = Closed;
		if (h != null)
			h();
	}

	private void RaiseNavigate(string page)
	{
		Action<string> h = NavigateRequested;
		if (h != null)
			h(page);
	}

	private void RaiseToast(string message, string tone)
	{
		Action<string, string> h = ToastRequested;
		if (h != null)
			h(message, tone);
	}
}
