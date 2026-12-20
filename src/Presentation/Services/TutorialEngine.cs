using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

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
			Description = "A quick 10-step walkthrough covering your drives, scans, storage trends, developer files, safe cleanup, and settings.",
			EstimatedTime = "2 min",
			IconName = "compass"
		};

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-metrics",
			Title = "See your storage at a glance",
			Description = "Summary cards show total capacity, free space, warnings, and recent change right at the top.",
			TargetPage = "Overview",
			TargetKey = "dashboard.metrics",
			ActionHint = "Updates automatically after every scan.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-drives",
			Title = "Check each drive",
			Description = "Compare used and available space across your selected drives and catch low-space warnings early.",
			TargetPage = "Overview",
			TargetKey = "dashboard.drives",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-scan",
			Title = "Run a read-only scan",
			Description = "Click Scan now to measure your drives locally. Nothing is ever moved, modified, or uploaded.",
			TargetPage = "Overview",
			TargetKey = "dashboard.scan",
			ActionHint = "Press Ctrl+R anytime to reload the latest saved report.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-folders",
			Title = "Spot the biggest folders",
			Description = "See which folders take the most room or grew fastest since your last snapshot.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-explorer",
			Title = "Explore inside folders",
			Description = "Drill down folder by folder, filter by name, and sort by total size or recent growth.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "Press Ctrl+F to jump straight to the filter box.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-analytics",
			Title = "Track storage growth",
			Description = "Review free-space history to tell steady growth apart from a sudden download or build spike.",
			TargetPage = "Analytics",
			TargetKey = "analytics.chart",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-dev-dups",
			Title = "Check duplicates and developer files",
			Description = "Review Find duplicates here to spot identical copies without double-counting hard links, or open Developer files to inspect build outputs and caches.",
			TargetPage = "Duplicates",
			TargetKey = "nav.duplicates",
			ActionHint = "Protected virtual disks and databases stay clearly marked.",
			OptionalActionLabel = "",
			ActionKind = ""
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-cleanup",
			Title = "Review cleanup safely",
			Description = "Nothing is deleted automatically. Cleanup always confirms your choices first and moves items to the Recycle Bin.",
			TargetPage = "Cleanup",
			TargetKey = "cleanup.list",
			ActionHint = "Restore items anytime from the Windows Recycle Bin.",
			OptionalActionLabel = "Preview safe confirmation",
			ActionKind = "SimulatedCleanup"
		});

		tour.Steps.Add(new TutorialStep
		{
			Id = "step-settings",
			Title = "Customize Storage Watch",
			Description = "Pick Light, Dark, or System themes, tune alerts, exclude folders, or pause automatic monitoring.",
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
			Description = "Press F1 anytime for contextual help, glossary definitions, or short task-based guides.",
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

		// 1. Find what's filling my drive
		TutorialDefinition findFilling = new TutorialDefinition
		{
			Id = "find-filling",
			Title = "Find what's filling my drive",
			Description = "Run a quick read-only scan and spot your heaviest folders right away.",
			EstimatedTime = "45 sec",
			IconName = "hard-drive"
		};
		findFilling.Steps.Add(new TutorialStep
		{
			Id = "ff-1",
			Title = "Start a read-only scan",
			Description = "Click Scan now to refresh drive usage and folder sizes locally without changing any files.",
			TargetPage = "Overview",
			TargetKey = "dashboard.scan",
			ActionHint = "Only one scan runs at a time to keep your PC responsive.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		findFilling.Steps.Add(new TutorialStep
		{
			Id = "ff-2",
			Title = "Check capacity and growth",
			Description = "Summary cards show free space, warning status, and recent change at a glance.",
			TargetPage = "Overview",
			TargetKey = "dashboard.metrics",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		findFilling.Steps.Add(new TutorialStep
		{
			Id = "ff-3",
			Title = "Review top folders",
			Description = "Start with the biggest or fastest-growing folders listed here before drilling deeper.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(findFilling);

		// 2. Find large files
		TutorialDefinition largeFiles = new TutorialDefinition
		{
			Id = "large-files",
			Title = "Find large files",
			Description = "Sort and filter folders to quickly track down heavy Downloads, videos, and backups.",
			EstimatedTime = "45 sec",
			IconName = "folder-open"
		};
		largeFiles.Steps.Add(new TutorialStep
		{
			Id = "lf-1",
			Title = "Start with top folders",
			Description = "Dashboard highlights the largest folders from your latest scan for quick wins.",
			TargetPage = "Overview",
			TargetKey = "dashboard.folders",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		largeFiles.Steps.Add(new TutorialStep
		{
			Id = "lf-2",
			Title = "Drill down in Explore storage",
			Description = "Sort by size, filter by name, and step inside nested folders without rescanning.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "Press Ctrl+F to focus the filter box.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(largeFiles);

		// 3. Understand developer files
		TutorialDefinition devStorage = new TutorialDefinition
		{
			Id = "dev-storage",
			Title = "Understand developer files",
			Description = "Tell regenerable build outputs apart from shared caches and protected virtual disks.",
			EstimatedTime = "1 min",
			IconName = "code-2"
		};
		devStorage.Steps.Add(new TutorialStep
		{
			Id = "dev-1",
			Title = "Review safety labels",
			Description = "Folders like node_modules, bin/obj, and caches are grouped by ecosystem and regenerability.",
			TargetPage = "Developer",
			TargetKey = "",
			ActionHint = "Protected files like .vhdx and databases are clearly flagged.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		devStorage.Steps.Add(new TutorialStep
		{
			Id = "dev-2",
			Title = "Confirm before removing",
			Description = "Send eligible folders to Review cleanup or run an ecosystem's official cleanup command when shown.",
			TargetPage = "Cleanup",
			TargetKey = "cleanup.list",
			ActionHint = "",
			OptionalActionLabel = "Preview safe confirmation",
			ActionKind = "SimulatedCleanup"
		});
		tours.Add(devStorage);

		// 4. Find duplicates
		TutorialDefinition duplicates = new TutorialDefinition
		{
			Id = "duplicates",
			Title = "Find duplicates",
			Description = "Locate identical file copies safely while respecting NTFS hard links.",
			EstimatedTime = "45 sec",
			IconName = "copy"
		};
		duplicates.Steps.Add(new TutorialStep
		{
			Id = "dup-1",
			Title = "Open Find duplicates",
			Description = "Files are grouped by size first, then verified by content hash to keep checks fast.",
			TargetPage = "Duplicates",
			TargetKey = "nav.duplicates",
			ActionHint = "Online-only cloud files are skipped automatically.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		duplicates.Steps.Add(new TutorialStep
		{
			Id = "dup-2",
			Title = "Check hard links first",
			Description = "Shared NTFS hard links only free space after every link to that data is removed.",
			TargetPage = "Duplicates",
			TargetKey = "",
			ActionHint = "Verify which copy you want to keep before recycling extras.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(duplicates);

		// 5. Review cleanup safely
		TutorialDefinition safeCleanup = new TutorialDefinition
		{
			Id = "safe-cleanup",
			Title = "Review cleanup safely",
			Description = "See how explicit confirmation and the Recycle Bin protect your files.",
			EstimatedTime = "45 sec",
			IconName = "shield-check"
		};
		safeCleanup.Steps.Add(new TutorialStep
		{
			Id = "sc-1",
			Title = "Choose items deliberately",
			Description = "Nothing is ever removed automatically. Review each path and size estimate before confirming.",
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
			Description = "Confirmed items go to the Windows Recycle Bin so you can restore them if you change your mind.",
			TargetPage = "Cleanup",
			TargetKey = "",
			ActionHint = "Open Recycle Bin, right-click the item, and select Restore.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(safeCleanup);

		// 6. Monitor storage automatically
		TutorialDefinition alerts = new TutorialDefinition
		{
			Id = "alerts",
			Title = "Monitor storage automatically",
			Description = "Set up lightweight daily checks, quiet hours, cooldowns, and folder exclusions.",
			EstimatedTime = "45 sec",
			IconName = "bell"
		};
		alerts.Steps.Add(new TutorialStep
		{
			Id = "al-1",
			Title = "Adjust checks and alerts",
			Description = "Choose when daily free-space checks run, tune warning levels, mute quiet hours, or exclude slow folders.",
			TargetPage = "Settings",
			TargetKey = "settings.monitoring",
			ActionHint = "Disable the scheduled task anytime in Settings → Monitoring for manual-only scans.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(alerts);

		// 7. Understand historical growth
		TutorialDefinition snapshots = new TutorialDefinition
		{
			Id = "compare-snapshots",
			Title = "Understand historical growth",
			Description = "Use local snapshots and trends to see why free space changed over time.",
			EstimatedTime = "45 sec",
			IconName = "history"
		};
		snapshots.Steps.Add(new TutorialStep
		{
			Id = "sn-1",
			Title = "Read your growth chart",
			Description = "Storage trends plots local free-space history so steady growth and sudden drops stand out clearly.",
			TargetPage = "Analytics",
			TargetKey = "analytics.chart",
			ActionHint = "All trend history stays inside your local Reports folder.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		snapshots.Steps.Add(new TutorialStep
		{
			Id = "sn-2",
			Title = "Compare folder deltas",
			Description = "Sort by delta in Explore storage to pinpoint which folder grew between snapshots.",
			TargetPage = "Explorer",
			TargetKey = "explorer.workspace",
			ActionHint = "",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(snapshots);

		// 8. Customize Storage Watch
		TutorialDefinition customize = new TutorialDefinition
		{
			Id = "customize",
			Title = "Customize Storage Watch",
			Description = "Switch themes, adjust motion preferences, and tailor your sidebar and start page.",
			EstimatedTime = "30 sec",
			IconName = "settings"
		};
		customize.Steps.Add(new TutorialStep
		{
			Id = "cz-1",
			Title = "Pick your theme",
			Description = "Choose Follow system, Porcelain Light, or Carbon Dark — changes apply immediately.",
			TargetPage = "Settings",
			TargetKey = "settings.appearance",
			ActionHint = "",
			OptionalActionLabel = "Preview theme toggle",
			ActionKind = "PreviewTheme"
		});
		customize.Steps.Add(new TutorialStep
		{
			Id = "cz-2",
			Title = "Find help anytime",
			Description = "Press F1 on any screen to open Help & tutorials with offline guides, glossary terms, and keyboard shortcuts.",
			TargetPage = "Help",
			TargetKey = "nav.help",
			ActionHint = "Press Ctrl+B anytime to expand or collapse the sidebar.",
			OptionalActionLabel = "",
			ActionKind = ""
		});
		tours.Add(customize);

		return tours;
	}

	internal static TutorialDefinition FindById(string id)
	{
		if (string.IsNullOrEmpty(id))
			return null;

		if (string.Equals(id, MainTourId, StringComparison.OrdinalIgnoreCase))
			return GetMainTour();

		// Preserve backward-compatible aliases for earlier links and saved records
		string resolvedId = id;
		if (string.Equals(id, "first-scan", StringComparison.OrdinalIgnoreCase))
			resolvedId = "find-filling";
		else if (string.Equals(id, "disk-measurements", StringComparison.OrdinalIgnoreCase))
			resolvedId = "compare-snapshots";

		List<TutorialDefinition> contextual = GetContextualTours();
		for (int i = 0; i < contextual.Count; i++)
		{
			if (string.Equals(contextual[i].Id, resolvedId, StringComparison.OrdinalIgnoreCase))
				return contextual[i];
		}
		return null;
	}
}

internal sealed class TutorialOverlay : Grid
{
	private const double SpotlightPadding = 8.0;
	private const double SpotlightRadius = 10.0;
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
	private int _stepGeneration;
	private bool _layoutHooked;
	private bool _themeHooked;
	private bool _updating;
	private bool _broughtIntoViewForStep;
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
		_ringPath.StrokeThickness = 2.5;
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

		SizeChanged += delegate
		{
			if (IsActive)
				ForceReposition();
		};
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
		HookEvents();
		ApplyCurrentStep();
		Focus();
	}

	internal void Stop(bool completed)
	{
		TutorialDefinition finished = _currentTour;
		_currentTour = null;
		_currentIndex = 0;
		_stepGeneration++;
		UnhookEvents();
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

	// Allows MainWindow (for example after sidebar expand/collapse) to refresh the spotlight cleanly.
	internal void ForceReposition()
	{
		if (!IsActive)
			return;

		_lastHostRect = Rect.Empty;
		_lastHoleRect = Rect.Empty;
		_hasLastHole = false;

		UpdateSpotlight();

		int gen = _stepGeneration;
		Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
		{
			if (IsActive && _stepGeneration == gen)
			{
				_lastHostRect = Rect.Empty;
				_lastHoleRect = Rect.Empty;
				_hasLastHole = false;
				UpdateSpotlight();
			}
		}));
	}

	private void ApplyCurrentStep()
	{
		if (_currentTour == null || _currentIndex < 0 || _currentIndex >= _currentTour.Steps.Count)
			return;

		_stepGeneration++;
		int gen = _stepGeneration;
		_broughtIntoViewForStep = false;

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

		// Invalidate previous step geometry immediately so target highlights without stale frame lag
		_lastHostRect = Rect.Empty;
		_lastHoleRect = Rect.Empty;
		_hasLastHole = false;

		// Immediate attempt if target is already laid out with non-zero dimensions
		TryBringTargetIntoView(step);
		UpdateSpotlight();

		// Follow up after Loaded and Render passes to lock onto newly navigated / scrolled targets
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
		{
			if (!IsActive || _stepGeneration != gen)
				return;
			TryBringTargetIntoView(step);
			_lastHoleRect = Rect.Empty;
			_hasLastHole = false;
			UpdateSpotlight();
		}));

		Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
		{
			if (!IsActive || _stepGeneration != gen)
				return;
			UpdateSpotlight();
		}));
	}

	private void TryBringTargetIntoView(TutorialStep step)
	{
		if (_broughtIntoViewForStep || step == null || string.IsNullOrEmpty(step.TargetKey) || TargetResolver == null)
			return;

		FrameworkElement target = TargetResolver(step.TargetKey);
		if (target == null || target.Visibility != Visibility.Visible)
			return;

		if (IsInsideScrollViewer(target))
		{
			_broughtIntoViewForStep = true;
			try
			{
				target.BringIntoView();
			}
			catch (InvalidOperationException)
			{
			}
		}
	}

	private static bool IsInsideScrollViewer(DependencyObject node)
	{
		DependencyObject current = node;
		while (current != null)
		{
			DependencyObject parent = null;
			if (current is Visual)
				parent = VisualTreeHelper.GetParent(current);
			if (parent == null)
				parent = LogicalTreeHelper.GetParent(current);
			if (parent is ScrollViewer)
				return true;
			current = parent;
		}
		return false;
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

	private void HookEvents()
	{
		if (!_layoutHooked)
		{
			_layoutHooked = true;
			LayoutUpdated += OnLayoutUpdated;
		}
		if (!_themeHooked)
		{
			_themeHooked = true;
			DesignTokens.ThemeChanged += OnThemeChanged;
		}
	}

	private void UnhookEvents()
	{
		if (_layoutHooked)
		{
			_layoutHooked = false;
			LayoutUpdated -= OnLayoutUpdated;
		}
		if (_themeHooked)
		{
			_themeHooked = false;
			DesignTokens.ThemeChanged -= OnThemeChanged;
		}
	}

	private void OnThemeChanged(object sender, EventArgs e)
	{
		if (IsActive)
			ForceReposition();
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
				if (target != null && target.Visibility == Visibility.Visible && target.ActualWidth > 0 && target.ActualHeight > 0)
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
				RectangleGeometry holeGeom = new RectangleGeometry(holeRect, SpotlightRadius, SpotlightRadius);
				CombinedGeometry scrimGeom = new CombinedGeometry(GeometryCombineMode.Exclude, fullBounds, holeGeom);
				scrimGeom.Freeze();
				_scrimPath.Data = scrimGeom;

				RectangleGeometry ringGeom = new RectangleGeometry(holeRect, SpotlightRadius, SpotlightRadius);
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

			// Pick the side that fits cleanly without covering the target, breaking ties by largest margin.
			// Preferred order when tied: below -> above -> right -> left.
			double neededV = cardH + CardGap;
			double neededH = cardW + CardGap;

			int bestSide = -1; // 0=below, 1=above, 2=right, 3=left
			double bestMargin = -1.0;

			if (spaceBelow >= neededV && spaceBelow > bestMargin)
			{
				bestSide = 0;
				bestMargin = spaceBelow;
			}
			if (spaceAbove >= neededV && spaceAbove > bestMargin)
			{
				bestSide = 1;
				bestMargin = spaceAbove;
			}
			if (spaceRight >= neededH && spaceRight > bestMargin)
			{
				bestSide = 2;
				bestMargin = spaceRight;
			}
			if (spaceLeft >= neededH && spaceLeft > bestMargin)
			{
				bestSide = 3;
				bestMargin = spaceLeft;
			}

			if (bestSide == 0)
			{
				x = holeRect.Left + (holeRect.Width - cardW) * 0.5;
				y = holeRect.Bottom + CardGap;
			}
			else if (bestSide == 1)
			{
				x = holeRect.Left + (holeRect.Width - cardW) * 0.5;
				y = holeRect.Top - cardH - CardGap;
			}
			else if (bestSide == 2)
			{
				x = holeRect.Right + CardGap;
				y = holeRect.Top + (holeRect.Height - cardH) * 0.5;
			}
			else if (bestSide == 3)
			{
				x = holeRect.Left - cardW - CardGap;
				y = holeRect.Top + (holeRect.Height - cardH) * 0.5;
			}
			else
			{
				// None of the four sides can fit the card completely outside the spotlight.
				// Anchor to the corner on the side with the largest available space to minimize overlap.
				double maxMargin = Math.Max(Math.Max(spaceBelow, spaceAbove), Math.Max(spaceRight, spaceLeft));
				bool fillsViewport = holeRect.Width >= hostW - WindowMargin * 3 && holeRect.Height >= hostH - WindowMargin * 3;
				if (fillsViewport)
				{
					x = (hostW - cardW) * 0.5;
					y = (hostH - cardH) * 0.5;
				}
				else if (maxMargin == spaceRight)
				{
					x = hostW - cardW - WindowMargin;
					y = WindowMargin;
				}
				else if (maxMargin == spaceLeft)
				{
					x = WindowMargin;
					y = WindowMargin;
				}
				else if (maxMargin == spaceBelow)
				{
					x = hostW - cardW - WindowMargin;
					y = hostH - cardH - WindowMargin;
				}
				else
				{
					x = hostW - cardW - WindowMargin;
					y = WindowMargin;
				}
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
