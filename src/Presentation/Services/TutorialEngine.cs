using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// Guided interactive spotlight tour catalog and live-control overlay engine for Storage Watch v3.0.
// Uses DynamicResource brushes exclusively (zero hard-coded theme colors) and safe C# 5 syntax.

internal sealed class TutorialStep
{
	internal string Id;
	internal string Title;
	internal string Description;
	internal string TargetPage;
	internal string TargetKey;
	internal string ActionHint;
	internal string OptionalActionLabel;
	internal string ActionKind;
}

internal sealed class TutorialDefinition
{
	internal string Id;
	internal string Title;
	internal string Description;
	internal string EstimatedTime;
	internal string IconName;
	internal List<TutorialStep> Steps = new List<TutorialStep>();
}

internal static class TutorialCatalog
{
	internal const string MainTourId = "main-tour";

	internal static TutorialDefinition GetMainTour()
	{
		TutorialDefinition tour = new TutorialDefinition
		{
			Id = MainTourId,
			Title = "Storage Watch guided tour",
			Description = "Walk through the dashboard, explorer, analytics, developer insights, safe cleanup, and theme settings.",
			EstimatedTime = "2 min",
			IconName = "compass"
		};

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-metrics",
			Title = "Your storage at a glance",
			Description = "These summary cards highlight total capacity, free space, warning status, and recent growth so you can check disk health in a single glance.",
			TargetPage = "Overview",
			TargetKey = "dashboard.metrics",
			ActionHint = "Watch for changes after each scan.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-drives",
			Title = "Understanding your drives",
			Description = "Each drive card shows used and available space for a fixed disk. Click a drive to focus your view or spot low-space warnings early.",
			TargetPage = "Overview",
			TargetKey = "dashboard.drives",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-scan",
			Title = "Running a scan",
			Description = "Click Scan now to run a read-only metadata pass over your monitored drives. Your files are never modified, moved, or uploaded.",
			TargetPage = "Overview",
			TargetKey = "dashboard.scan",
			ActionHint = "Tip: Press Ctrl+R anytime to reload the latest report.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-folders",
			Title = "Finding large folders",
			Description = "Review the largest and fastest-growing folders right on the dashboard to see what is consuming space before digging deeper.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-explorer",
			Title = "Exploring storage",
			Description = "Drill down folder by folder, filter by name or type, and sort by total size or growth delta since your previous snapshot.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "Press Ctrl+F on list views to jump straight to the filter box.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-analytics",
			Title = "Understanding storage growth",
			Description = "Track free space over time and compare snapshots to distinguish steady growth from a sudden drop after a big download or build.",
			TargetPage = "Analytics",
			TargetKey = "analytics.chart",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-dev-dups",
			Title = "Developer artifacts and duplicates",
			Description = "Inspect build outputs, package caches, and ecosystems here, or open Duplicates to find identical files while respecting NTFS hard links.",
			TargetPage = "Developer",
			TargetKey = "nav.duplicates",
			ActionHint = "Protected virtual disks and databases are flagged clearly.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-cleanup",
			Title = "Safe cleanup",
			Description = "Nothing is ever deleted automatically. Cleanup always lets you review selected items first, confirm explicitly, and send them to the Recycle Bin.",
			TargetPage = "Cleanup",
			TargetKey = "cleanup.list",
			ActionHint = "Recycled items can always be restored from the Windows Recycle Bin.",
			OptionalActionLabel = "Preview safe confirmation",
			ActionKind = "SimulatedCleanup"
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-settings",
			Title = "Personalize your experience",
			Description = "Switch between System, Porcelain Light, and Carbon Dark themes, tune alert thresholds, add folder exclusions, or manage scheduled monitoring.",
			TargetPage = "Settings",
			TargetKey = "settings.appearance",
			ActionHint = "",
			OptionalActionLabel = "Preview theme toggle",
			ActionKind = "PreviewTheme"
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-done",
			Title = "You're all set",
			Description = "You can reopen this tour, browse all 20 offline help articles, or try shorter topic guides anytime by pressing F1 or using Ctrl+K.",
			TargetPage = "Overview",
			TargetKey = "",
			ActionHint = "Press Finish to start exploring Storage Watch.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		return tour;
	}

	internal static List<TutorialDefinition> GetContextualTours()
	{
		List<TutorialDefinition> tours = new List<TutorialDefinition>();

		// 1. Running your first scan
		TutorialDefinition firstScan = new TutorialDefinition
		{
			Id = "first-scan",
			Title = "Running your first scan",
			Description = "Start a read-only scan and see where your baseline metrics appear.",
			EstimatedTime = "45 sec",
			IconName = "play"
		};
		firstScan.Steps.Add(new TutorialStep
		{
			Id = "fs-1",
			Title = "Choose Scan now",
			Description = "Click Scan now to scan monitored drives locally. Scanning reads metadata only and leaves your files untouched.",
			TargetPage = "Overview",
			TargetKey = "dashboard.scan",
			ActionHint = "Only one scan runs at a time to keep disk I/O calm.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		firstScan.Steps.Add(new TutorialStep
		{
			Id = "fs-2",
			Title = "Check summary cards",
			Description = "Once the scan completes, these cards update with total capacity, free space, and weekly change.",
			TargetPage = "Overview",
			TargetKey = "dashboard.metrics",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		firstScan.Steps.Add(new TutorialStep
		{
			Id = "fs-3",
			Title = "Inspect top folders",
			Description = "Review the biggest folders right away or click through to Explorer for deeper sorting.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(firstScan);

		// 2. Understanding disk measurements
		TutorialDefinition measurements = new TutorialDefinition
		{
			Id = "disk-measurements",
			Title = "Understanding disk measurements",
			Description = "Learn how used space, allocated bytes, and hard links affect reported totals.",
			EstimatedTime = "1 min",
			IconName = "hard-drive"
		};
		measurements.Steps.Add(new TutorialStep
		{
			Id = "dm-1",
			Title = "Drive capacity overview",
			Description = "Drive cards compare used and free bytes reported directly by the Windows volume.",
			TargetPage = "Overview",
			TargetKey = "dashboard.drives",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		measurements.Steps.Add(new TutorialStep
		{
			Id = "dm-2",
			Title = "Logical vs allocated size",
			Description = "In Explorer, folder sizes account for local disk metadata. Sparse files, compressed files, and cloud placeholders may occupy less allocated space than their logical size.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "Hard links and junctions are handled safely to avoid double-counting.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(measurements);

		// 3. Finding large files
		TutorialDefinition largeFiles = new TutorialDefinition
		{
			Id = "large-files",
			Title = "Finding large files",
			Description = "Filter and sort folders and files to quickly locate heavy space users.",
			EstimatedTime = "45 sec",
			IconName = "folder-open"
		};
		largeFiles.Steps.Add(new TutorialStep
		{
			Id = "lf-1",
			Title = "Start with top folders",
			Description = "Overview surfaces the heaviest folders from your latest report so you can spot quick wins first.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		largeFiles.Steps.Add(new TutorialStep
		{
			Id = "lf-2",
			Title = "Drill down in Explorer",
			Description = "Use Explorer to filter by path, sort by size, and navigate inside nested folders without rescanning.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "Press Ctrl+F to focus the filter input quickly.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(largeFiles);

		// 4. Reviewing duplicate files
		TutorialDefinition duplicates = new TutorialDefinition
		{
			Id = "duplicates",
			Title = "Reviewing duplicate files",
			Description = "Spot identical copies safely without being misled by NTFS hard links.",
			EstimatedTime = "1 min",
			IconName = "copy"
		};
		duplicates.Steps.Add(new TutorialStep
		{
			Id = "dup-1",
			Title = "Open the Duplicates view",
			Description = "Duplicates groups identical files by size first, then verifies matches by content hash so scans stay fast.",
			TargetPage = "Duplicates",
			TargetKey = "nav.duplicates",
			ActionHint = "Cloud-only placeholders are skipped to avoid unintended downloads.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		duplicates.Steps.Add(new TutorialStep
		{
			Id = "dup-2",
			Title = "Review hard links carefully",
			Description = "Paths pointing to the same NTFS file data are marked as hard links. Removing only one link will not free disk space until all links are removed.",
			TargetPage = "Duplicates",
			TargetKey = "",
			ActionHint = "Always double-check which copy you want to keep before recycling extras.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(duplicates);

		// 5. Understanding developer storage
		TutorialDefinition devStorage = new TutorialDefinition
		{
			Id = "dev-storage",
			Title = "Understanding developer storage",
			Description = "Separate regenerable build folders from shared caches and protected virtual disks.",
			EstimatedTime = "1 min",
			IconName = "code-2"
		};
		devStorage.Steps.Add(new TutorialStep
		{
			Id = "dev-1",
			Title = "Ecosystem classification",
			Description = "Storage Watch classifies folders such as node_modules, bin/obj, build caches, and virtual disks so you know what can be regenerated.",
			TargetPage = "Developer",
			TargetKey = "",
			ActionHint = "Protected files such as .vhdx and database files are flagged clearly.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		devStorage.Steps.Add(new TutorialStep
		{
			Id = "dev-2",
			Title = "Review before cleaning",
			Description = "When an ecosystem provides an official cleanup command, review it carefully or send eligible folders to Cleanup for Recycle Bin confirmation.",
			TargetPage = "Cleanup",
			TargetKey = "cleanup.list",
			ActionHint = "",
			OptionalActionLabel = "Preview safe confirmation",
			ActionKind = "SimulatedCleanup"
		});
		tours.Add(devStorage);

		// 6. Comparing snapshots
		TutorialDefinition snapshots = new TutorialDefinition
		{
			Id = "compare-snapshots",
			Title = "Comparing snapshots",
			Description = "See how your free space has changed over days, weeks, or sudden drops.",
			EstimatedTime = "45 sec",
			IconName = "history"
		};
		snapshots.Steps.Add(new TutorialStep
		{
			Id = "sn-1",
			Title = "Read the growth chart",
			Description = "Analytics plots your local free-space history so you can spot steady leaks or sharp drops right away.",
			TargetPage = "Analytics",
			TargetKey = "analytics.chart",
			ActionHint = "All trend data stays in your local Reports folder.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		snapshots.Steps.Add(new TutorialStep
		{
			Id = "sn-2",
			Title = "Follow deltas in Explorer",
			Description = "Sort folders by delta in Explorer to match a free-space drop with the exact directory that grew.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(snapshots);

		// 7. Configuring alerts
		TutorialDefinition alerts = new TutorialDefinition
		{
			Id = "alerts",
			Title = "Configuring alerts",
			Description = "Tune low-space warnings, quiet hours, cooldowns, exclusions, and scheduled checks.",
			EstimatedTime = "45 sec",
			IconName = "bell"
		};
		alerts.Steps.Add(new TutorialStep
		{
			Id = "al-1",
			Title = "Alert and schedule settings",
			Description = "Adjust your low-space percentage, sudden-drop threshold, notification cooldown, quiet hours, and excluded folders inside Settings.",
			TargetPage = "Settings",
			TargetKey = "settings.appearance",
			ActionHint = "Turn off Scheduled Monitoring anytime if you prefer manual checks only.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(alerts);

		// 8. Reviewing cleanup safely
		TutorialDefinition safeCleanup = new TutorialDefinition
		{
			Id = "safe-cleanup",
			Title = "Reviewing cleanup safely",
			Description = "Practice how Recycle Bin confirmation keeps your files protected.",
			EstimatedTime = "45 sec",
			IconName = "shield-check"
		};
		safeCleanup.Steps.Add(new TutorialStep
		{
			Id = "sc-1",
			Title = "Select items deliberately",
			Description = "Only explicitly eligible folders appear here. Nothing is ever queued or removed automatically.",
			TargetPage = "Cleanup",
			TargetKey = "cleanup.list",
			ActionHint = "",
			OptionalActionLabel = "Preview safe confirmation",
			ActionKind = "SimulatedCleanup"
		});
		safeCleanup.Steps.Add(new TutorialStep
		{
			Id = "sc-2",
			Title = "Recycle Bin recovery",
			Description = "Every confirmed cleanup sends items to the Windows Recycle Bin so you can restore them anytime if you change your mind.",
			TargetPage = "Cleanup",
			TargetKey = "",
			ActionHint = "Open Recycle Bin, right-click any item, and click Restore.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(safeCleanup);

		return tours;
	}

	internal static TutorialDefinition FindById(string id)
	{
		if (string.IsNullOrEmpty(id))
			return null;

		if (string.Equals(id, MainTourId, StringComparison.OrdinalIgnoreCase))
			return GetMainTour();

		List<TutorialDefinition> contextual = GetContextualTours();
		for (int i = 0; i < contextual.Count; i++)
		{
			if (string.Equals(contextual[i].Id, id, StringComparison.OrdinalIgnoreCase))
				return contextual[i];
		}
		return null;
	}
}

internal sealed class TutorialOverlay : Grid
{
	private const double SpotlightPadding = 8.0;
	private const double CardWidth = 360.0;
	private const double CardGap = 14.0;
	private const double WindowMargin = 16.0;

	private readonly Canvas _scrimCanvas;
	private readonly Path _scrimPath;
	private readonly Path _ringPath;
	private readonly Border _card;
	private readonly TextBlock _stepCounter;
	private readonly StackPanel _dotsPanel;
	private readonly TextBlock _titleText;
	private readonly TextBlock _descText;
	private readonly TextBlock _hintText;
	private readonly Button _actionButton;
	private readonly Button _prevButton;
	private readonly Button _skipButton;
	private readonly Button _nextButton;

	private TutorialDefinition _currentTour;
	private int _currentIndex;
	private bool _layoutHooked;
	private bool _updating;
	private Rect _lastHostRect = Rect.Empty;
	private Rect _lastHoleRect = Rect.Empty;
	private bool _hasLastHole;

	internal event Action<string> NavigateRequested;
	internal event Action<string> TutorialActionRequested;
	internal event Action<TutorialDefinition, bool> TourClosed;

	internal Func<string, FrameworkElement> TargetResolver { get; set; }

	internal bool IsActive { get { return Visibility == Visibility.Visible && _currentTour != null; } }
	internal TutorialDefinition CurrentTour { get { return _currentTour; } }
	internal int CurrentIndex { get { return _currentIndex; } }

	internal TutorialOverlay()
	{
		Visibility = Visibility.Collapsed;
		Focusable = true;
		ClipToBounds = true;
		Panel.SetZIndex(this, 900);
		AutomationProperties.SetName(this, "Guided tutorial overlay");

		_scrimCanvas = new Canvas();
		_scrimCanvas.IsHitTestVisible = true;
		_scrimCanvas.Background = Brushes.Transparent;

		_scrimPath = new Path();
		_scrimPath.IsHitTestVisible = true;
		_scrimPath.SetResourceReference(Shape.FillProperty, "ScrimBrush");

		_ringPath = new Path();
		_ringPath.IsHitTestVisible = false;
		_ringPath.StrokeThickness = 2.0;
		_ringPath.Fill = Brushes.Transparent;
		_ringPath.SetResourceReference(Shape.StrokeProperty, "FocusRingBrush");

		_scrimCanvas.Children.Add(_scrimPath);
		_scrimCanvas.Children.Add(_ringPath);
		Children.Add(_scrimCanvas);

		// Anchored tooltip card
		_card = new Border();
		_card.Width = CardWidth;
		_card.CornerRadius = DesignTokens.RadiusPanel;
		_card.BorderThickness = new Thickness(1);
		_card.Padding = new Thickness(20, 18, 20, 18);
		_card.HorizontalAlignment = HorizontalAlignment.Left;
		_card.VerticalAlignment = VerticalAlignment.Top;
		_card.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		_card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		StackPanel stack = new StackPanel();

		// Header: step counter + dots
		Grid header = new Grid();
		header.Margin = new Thickness(0, 0, 0, 12);
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_stepCounter = new TextBlock();
		_stepCounter.FontFamily = BrandFonts.Mono;
		_stepCounter.FontSize = 11.5;
		_stepCounter.VerticalAlignment = VerticalAlignment.Center;
		_stepCounter.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		Grid.SetColumn(_stepCounter, 0);
		header.Children.Add(_stepCounter);

		_dotsPanel = new StackPanel();
		_dotsPanel.Orientation = Orientation.Horizontal;
		_dotsPanel.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(_dotsPanel, 1);
		header.Children.Add(_dotsPanel);

		stack.Children.Add(header);

		// Title
		_titleText = new TextBlock();
		_titleText.FontFamily = BrandFonts.Ui;
		_titleText.FontSize = 17;
		_titleText.FontWeight = FontWeights.SemiBold;
		_titleText.TextWrapping = TextWrapping.Wrap;
		_titleText.Margin = new Thickness(0, 0, 0, 8);
		_titleText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
		stack.Children.Add(_titleText);

		// Calm description
		_descText = new TextBlock();
		_descText.FontFamily = BrandFonts.Ui;
		_descText.FontSize = 13.5;
		_descText.LineHeight = 20;
		_descText.TextWrapping = TextWrapping.Wrap;
		_descText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
		stack.Children.Add(_descText);

		// Optional action hint
		_hintText = new TextBlock();
		_hintText.FontFamily = BrandFonts.Ui;
		_hintText.FontSize = 12;
		_hintText.TextWrapping = TextWrapping.Wrap;
		_hintText.Margin = new Thickness(0, 10, 0, 0);
		_hintText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		_hintText.Visibility = Visibility.Collapsed;
		stack.Children.Add(_hintText);

		// Optional interactive action button
		_actionButton = new Button();
		_actionButton.HorizontalAlignment = HorizontalAlignment.Left;
		_actionButton.Margin = new Thickness(0, 12, 0, 0);
		_actionButton.Height = 32;
		_actionButton.Padding = new Thickness(12, 0, 12, 0);
		_actionButton.FontSize = 12.5;
		_actionButton.Visibility = Visibility.Collapsed;
		ApplyButtonStyle(_actionButton, "SwSecondaryButton");
		_actionButton.Click += OnOptionalActionClick;
		stack.Children.Add(_actionButton);

		// Footer divider
		Border divider = new Border();
		divider.Height = 1;
		divider.Margin = new Thickness(0, 16, 0, 14);
		divider.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		stack.Children.Add(divider);

		// Footer controls: Skip on left, Previous + Next/Finish on right
		Grid footer = new Grid();
		footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_skipButton = new Button();
		_skipButton.Content = "Skip";
		_skipButton.Height = 34;
		_skipButton.Padding = new Thickness(10, 0, 10, 0);
		ApplyButtonStyle(_skipButton, "SwGhostButton");
		_skipButton.Click += delegate { Skip(); };
		Grid.SetColumn(_skipButton, 0);
		footer.Children.Add(_skipButton);

		_prevButton = new Button();
		_prevButton.Content = "Previous";
		_prevButton.Height = 34;
		_prevButton.Padding = new Thickness(12, 0, 12, 0);
		_prevButton.Margin = new Thickness(0, 0, 8, 0);
		ApplyButtonStyle(_prevButton, "SwSecondaryButton");
		_prevButton.Click += delegate { Previous(); };
		Grid.SetColumn(_prevButton, 2);
		footer.Children.Add(_prevButton);

		_nextButton = new Button();
		_nextButton.Content = "Next";
		_nextButton.Height = 34;
		_nextButton.Padding = new Thickness(14, 0, 14, 0);
		ApplyButtonStyle(_nextButton, "SwPrimaryButton");
		_nextButton.Click += delegate { Next(); };
		Grid.SetColumn(_nextButton, 3);
		footer.Children.Add(_nextButton);

		stack.Children.Add(footer);

		_card.Child = stack;
		Children.Add(_card);

		SizeChanged += delegate { UpdateSpotlight(); };
		PreviewKeyDown += OnOverlayKeyDown;
	}

	private static void ApplyButtonStyle(Button button, string styleKey)
	{
		object styleObj = Application.Current != null ? Application.Current.TryFindResource(styleKey) : null;
		Style style = styleObj as Style;
		if (style != null)
		{
			button.Style = style;
		}
		else
		{
			button.FontFamily = BrandFonts.Ui;
			button.Cursor = Cursors.Hand;
		}
	}

	internal void Start(TutorialDefinition tour, int startIndex)
	{
		if (tour == null || tour.Steps == null || tour.Steps.Count == 0)
			return;

		_currentTour = tour;
		if (startIndex < 0) startIndex = 0;
		if (startIndex >= tour.Steps.Count) startIndex = tour.Steps.Count - 1;
		_currentIndex = startIndex;

		_lastHostRect = Rect.Empty;
		_lastHoleRect = Rect.Empty;
		_hasLastHole = false;

		Visibility = Visibility.Visible;
		HookLayoutUpdated();
		ApplyCurrentStep();
		Focus();
	}

	internal void Stop(bool completed)
	{
		TutorialDefinition finished = _currentTour;
		_currentTour = null;
		_currentIndex = 0;
		UnhookLayoutUpdated();
		Visibility = Visibility.Collapsed;
		_scrimPath.Data = Geometry.Empty;
		_ringPath.Data = Geometry.Empty;

		if (finished != null)
		{
			Action<TutorialDefinition, bool> handler = TourClosed;
			if (handler != null)
				handler(finished, completed);
		}
	}

	internal void Next()
	{
		if (_currentTour == null)
			return;
		if (_currentIndex + 1 >= _currentTour.Steps.Count)
		{
			Stop(true);
			return;
		}
		_currentIndex++;
		ApplyCurrentStep();
	}

	internal void Previous()
	{
		if (_currentTour == null || _currentIndex <= 0)
			return;
		_currentIndex--;
		ApplyCurrentStep();
	}

	internal void Skip()
	{
		if (_currentTour == null)
			return;
		Stop(false);
	}

	private void ApplyCurrentStep()
	{
		if (_currentTour == null || _currentIndex < 0 || _currentIndex >= _currentTour.Steps.Count)
			return;

		TutorialStep step = _currentTour.Steps[_currentIndex];
		int total = _currentTour.Steps.Count;

		if (!string.IsNullOrEmpty(step.TargetPage))
		{
			Action<string> nav = NavigateRequested;
			if (nav != null)
				nav(step.TargetPage);
		}

		_stepCounter.Text = "Step " + (_currentIndex + 1).ToString() + " of " + total.ToString();
		RebuildProgressDots(total, _currentIndex);

		_titleText.Text = step.Title ?? string.Empty;
		_descText.Text = step.Description ?? string.Empty;

		if (!string.IsNullOrEmpty(step.ActionHint))
		{
			_hintText.Text = step.ActionHint;
			_hintText.Visibility = Visibility.Visible;
		}
		else
		{
			_hintText.Visibility = Visibility.Collapsed;
		}

		if (!string.IsNullOrEmpty(step.OptionalActionLabel) && !string.IsNullOrEmpty(step.ActionKind))
		{
			_actionButton.Content = step.OptionalActionLabel;
			_actionButton.Visibility = Visibility.Visible;
		}
		else
		{
			_actionButton.Visibility = Visibility.Collapsed;
		}

		_prevButton.IsEnabled = _currentIndex > 0;
		_prevButton.Visibility = _currentIndex > 0 ? Visibility.Visible : Visibility.Collapsed;
		bool isLast = (_currentIndex == total - 1);
		_nextButton.Content = isLast ? "Finish" : "Next";
		_skipButton.Visibility = isLast ? Visibility.Collapsed : Visibility.Visible;

		// Force a fresh geometry & tooltip placement after page navigation
		_lastHoleRect = Rect.Empty;
		_hasLastHole = false;

		Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
		{
			UpdateSpotlight();
		}));
		UpdateSpotlight();
	}

	private void RebuildProgressDots(int total, int activeIndex)
	{
		_dotsPanel.Children.Clear();
		for (int i = 0; i < total; i++)
		{
			Border dot = new Border();
			bool active = (i == activeIndex);
			dot.Width = active ? 16 : 6;
			dot.Height = 6;
			dot.CornerRadius = new CornerRadius(3);
			dot.Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0);
			if (active)
				dot.SetResourceReference(Border.BackgroundProperty, "PrimaryBtnBgBrush");
			else if (i < activeIndex)
				dot.SetResourceReference(Border.BackgroundProperty, "BorderStrongBrush");
			else
				dot.SetResourceReference(Border.BackgroundProperty, "BarTrackBrush");
			_dotsPanel.Children.Add(dot);
		}
	}

	private void OnOptionalActionClick(object sender, RoutedEventArgs e)
	{
		if (_currentTour == null || _currentIndex < 0 || _currentIndex >= _currentTour.Steps.Count)
			return;
		TutorialStep step = _currentTour.Steps[_currentIndex];
		if (!string.IsNullOrEmpty(step.ActionKind))
		{
			Action<string> handler = TutorialActionRequested;
			if (handler != null)
				handler(step.ActionKind);
		}
	}

	private void OnOverlayKeyDown(object sender, KeyEventArgs e)
	{
		if (!IsActive)
			return;
		if (e.Key == Key.Escape)
		{
			Skip();
			e.Handled = true;
		}
		else if (e.Key == Key.Right || e.Key == Key.Enter)
		{
			// Allow focused buttons to handle their own Enter click cleanly
			if (e.Key == Key.Enter && Keyboard.FocusedElement is Button)
				return;
			Next();
			e.Handled = true;
		}
		else if (e.Key == Key.Left && _currentIndex > 0)
		{
			Previous();
			e.Handled = true;
		}
	}

	private void HookLayoutUpdated()
	{
		if (!_layoutHooked)
		{
			_layoutHooked = true;
			LayoutUpdated += OnLayoutUpdated;
		}
	}

	private void UnhookLayoutUpdated()
	{
		if (_layoutHooked)
		{
			_layoutHooked = false;
			LayoutUpdated -= OnLayoutUpdated;
		}
	}

	private void OnLayoutUpdated(object sender, EventArgs e)
	{
		if (!IsActive || _updating)
			return;
		UpdateSpotlight();
	}

	internal void UpdateSpotlight()
	{
		if (!IsActive || _updating)
			return;

		double hostW = ActualWidth;
		double hostH = ActualHeight;
		if (hostW <= 1 || hostH <= 1)
			return;

		_updating = true;
		try
		{
			TutorialStep step = _currentTour.Steps[_currentIndex];
			Rect hostRect = new Rect(0, 0, hostW, hostH);
			Rect holeRect = Rect.Empty;
			bool hasHole = false;

			if (!string.IsNullOrEmpty(step.TargetKey) && TargetResolver != null)
			{
				FrameworkElement target = TargetResolver(step.TargetKey);
				if (target != null && target.IsVisible && target.ActualWidth > 0 && target.ActualHeight > 0)
				{
					try
					{
						GeneralTransform transform = target.TransformToVisual(this);
						Point topLeft = transform.Transform(new Point(0, 0));
						Point bottomRight = transform.Transform(new Point(target.ActualWidth, target.ActualHeight));
						Rect raw = new Rect(topLeft, bottomRight);
						raw.Inflate(SpotlightPadding, SpotlightPadding);
						raw.Intersect(hostRect);
						if (!raw.IsEmpty && raw.Width > 4 && raw.Height > 4)
						{
							holeRect = raw;
							hasHole = true;
						}
					}
					catch (InvalidOperationException)
					{
						hasHole = false;
					}
				}
			}

			bool hostChanged = !RectsClose(_lastHostRect, hostRect);
			bool holeChanged = (hasHole != _hasLastHole) || (hasHole && !RectsClose(_lastHoleRect, holeRect));
			if (!hostChanged && !holeChanged)
				return;

			_lastHostRect = hostRect;
			_lastHoleRect = holeRect;
			_hasLastHole = hasHole;

			RectangleGeometry fullBounds = new RectangleGeometry(hostRect);
			if (hasHole)
			{
				RectangleGeometry holeGeom = new RectangleGeometry(holeRect, 12, 12);
				CombinedGeometry scrimGeom = new CombinedGeometry(GeometryCombineMode.Exclude, fullBounds, holeGeom);
				scrimGeom.Freeze();
				_scrimPath.Data = scrimGeom;

				RectangleGeometry ringGeom = new RectangleGeometry(holeRect, 12, 12);
				ringGeom.Freeze();
				_ringPath.Data = ringGeom;
			}
			else
			{
				fullBounds.Freeze();
				_scrimPath.Data = fullBounds;
				_ringPath.Data = Geometry.Empty;
			}

			PositionCard(hostW, hostH, hasHole, holeRect);
		}
		finally
		{
			_updating = false;
		}
	}

	private void PositionCard(double hostW, double hostH, bool hasHole, Rect holeRect)
	{
		double maxCardW = Math.Max(260, Math.Min(CardWidth, hostW - WindowMargin * 2));
		_card.Width = maxCardW;
		_card.Measure(new Size(maxCardW, Math.Max(100, hostH - WindowMargin * 2)));
		double cardW = _card.DesiredSize.Width;
		double cardH = _card.DesiredSize.Height;
		if (cardW <= 0) cardW = maxCardW;
		if (cardH <= 0) cardH = 220;

		double x = (hostW - cardW) * 0.5;
		double y = (hostH - cardH) * 0.5;

		if (hasHole)
		{
			double spaceBelow = hostH - holeRect.Bottom - WindowMargin;
			double spaceAbove = holeRect.Top - WindowMargin;
			double spaceRight = hostW - holeRect.Right - WindowMargin;
			double spaceLeft = holeRect.Left - WindowMargin;

			if (spaceBelow >= cardH + CardGap)
			{
				// Prefer below target
				x = holeRect.Left + (holeRect.Width - cardW) * 0.5;
				y = holeRect.Bottom + CardGap;
			}
			else if (spaceAbove >= cardH + CardGap)
			{
				// Flip above target
				x = holeRect.Left + (holeRect.Width - cardW) * 0.5;
				y = holeRect.Top - cardH - CardGap;
			}
			else if (spaceRight >= cardW + CardGap)
			{
				// Place right of target
				x = holeRect.Right + CardGap;
				y = holeRect.Top + (holeRect.Height - cardH) * 0.5;
			}
			else if (spaceLeft >= cardW + CardGap)
			{
				// Place left of target
				x = holeRect.Left - cardW - CardGap;
				y = holeRect.Top + (holeRect.Height - cardH) * 0.5;
			}
			else
			{
				// Fallback to centered card when target fills almost the whole viewport
				x = (hostW - cardW) * 0.5;
				y = (hostH - cardH) * 0.5;
			}
		}

		// Clamp strictly inside host bounds
		double maxX = Math.Max(WindowMargin, hostW - cardW - WindowMargin);
		double maxY = Math.Max(WindowMargin, hostH - cardH - WindowMargin);
		if (x < WindowMargin) x = WindowMargin;
		if (x > maxX) x = maxX;
		if (y < WindowMargin) y = WindowMargin;
		if (y > maxY) y = maxY;

		_card.Margin = new Thickness(Math.Round(x), Math.Round(y), 0, 0);
	}

	private static bool RectsClose(Rect a, Rect b)
	{
		if (a.IsEmpty && b.IsEmpty) return true;
		if (a.IsEmpty || b.IsEmpty) return false;
		const double eps = 0.5;
		return Math.Abs(a.X - b.X) < eps
			&& Math.Abs(a.Y - b.Y) < eps
			&& Math.Abs(a.Width - b.Width) < eps
			&& Math.Abs(a.Height - b.Height) < eps;
	}
}
