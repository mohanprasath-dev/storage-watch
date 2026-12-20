using System;
using System.Collections.Generic;

// Offline help knowledge base, keyboard shortcuts, privacy summary, release notes,
// and third-party notices for Storage Watch v3.0. All content ships locally inside the app.

internal sealed class HelpArticle
{
	internal string Id;
	internal string Category;
	internal string Title;
	internal string Summary;
	internal string Body;
	internal string AdvancedNote;
	internal string[] Keywords;
	internal string RelatedTourId;
}

internal sealed class ShortcutEntry
{
	internal string Keys;
	internal string Action;
	internal string Category;
}

internal sealed class ThirdPartyNotice
{
	internal string Name;
	internal string Version;
	internal string License;
	internal string Url;
	internal string Summary;
}

internal static class HelpContent
{
	private static readonly List<HelpArticle> Articles = BuildArticles();

	internal static List<HelpArticle> GetArticles()
	{
		return new List<HelpArticle>(Articles);
	}

	internal static List<HelpArticle> Search(string query)
	{
		if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
			return new List<HelpArticle>(Articles);

		string needle = query.Trim();
		List<HelpArticle> matches = new List<HelpArticle>();
		for (int i = 0; i < Articles.Count; i++)
		{
			HelpArticle a = Articles[i];
			if (MatchesArticle(a, needle))
				matches.Add(a);
		}
		return matches;
	}

	private static bool MatchesArticle(HelpArticle article, string needle)
	{
		if (ContainsIgnoreCase(article.Title, needle)) return true;
		if (ContainsIgnoreCase(article.Category, needle)) return true;
		if (ContainsIgnoreCase(article.Summary, needle)) return true;
		if (ContainsIgnoreCase(article.Body, needle)) return true;
		if (article.Keywords != null)
		{
			for (int i = 0; i < article.Keywords.Length; i++)
			{
				if (ContainsIgnoreCase(article.Keywords[i], needle))
					return true;
			}
		}
		return false;
	}

	private static bool ContainsIgnoreCase(string source, string needle)
	{
		if (string.IsNullOrEmpty(source))
			return false;
		return source.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	internal static List<string> GetCategories()
	{
		List<string> categories = new List<string>();
		for (int i = 0; i < Articles.Count; i++)
		{
			string cat = Articles[i].Category;
			if (!string.IsNullOrEmpty(cat) && !categories.Contains(cat))
				categories.Add(cat);
		}
		return categories;
	}

	internal static List<ShortcutEntry> GetShortcuts()
	{
		return new List<ShortcutEntry>
		{
			new ShortcutEntry { Keys = "Ctrl+K", Action = "Open global search across pages, folders, settings, and help", Category = "Navigation" },
			new ShortcutEntry { Keys = "Ctrl+F", Action = "Focus the filter or search box on the current view", Category = "Navigation" },
			new ShortcutEntry { Keys = "Ctrl+R", Action = "Refresh the current view or reload the latest report", Category = "Actions" },
			new ShortcutEntry { Keys = "Ctrl+,", Action = "Open Settings", Category = "Navigation" },
			new ShortcutEntry { Keys = "Ctrl+B", Action = "Expand or collapse the navigation sidebar", Category = "Layout" },
			new ShortcutEntry { Keys = "Alt+Left", Action = "Navigate back to the previous page", Category = "Navigation" },
			new ShortcutEntry { Keys = "Alt+Right", Action = "Navigate forward to the next page", Category = "Navigation" },
			new ShortcutEntry { Keys = "F1", Action = "Open Help and guided tours", Category = "Help" },
			new ShortcutEntry { Keys = "Escape", Action = "Close the active dialog, search palette, or guided tour", Category = "General" },
			new ShortcutEntry { Keys = "Enter", Action = "Open the selected item or advance the active guided tour", Category = "General" }
		};
	}

	internal static List<ThirdPartyNotice> GetThirdPartyNotices()
	{
		return new List<ThirdPartyNotice>
		{
			new ThirdPartyNotice
			{
				Name = "Geist & Geist Mono Fonts",
				Version = "Static TTF bundle",
				License = "SIL Open Font License 1.1",
				Url = "https://github.com/vercel/geist-font",
				Summary = "Bundled locally alongside the executable for crisp offline UI and tabular numeric typography. No system installation or network requests are made."
			},
			new ThirdPartyNotice
			{
				Name = "Lucide Icons",
				Version = "Vector path subset",
				License = "ISC License",
				Url = "https://lucide.dev/",
				Summary = "Consistent minimal stroke iconography compiled directly into WPF vector geometries for crisp scaling at any DPI."
			},
			new ThirdPartyNotice
			{
				Name = ".NET Framework Runtime (WPF & WinForms)",
				Version = "4.8 (Windows inbox)",
				License = "Microsoft .NET Library / Windows OS component",
				Url = "https://dotnet.microsoft.com/",
				Summary = "Uses the inbox Windows desktop runtime with zero third-party native DLLs, zero bundled browser engines, and zero external network dependencies."
			}
		};
	}

	internal static List<string> GetPrivacyPoints()
	{
		return new List<string>
		{
			"100% local and offline: Storage Watch makes zero network requests and never uploads file names, paths, or diagnostics.",
			"Zero telemetry: There are no analytics SDKs, crash beacons, tracking identifiers, or remote configuration calls.",
			"Read-only scanning by default: Scans inspect folder metadata only and never modify, move, or delete your files.",
			"Explicit Recycle Bin cleanup: Nothing is ever deleted automatically. Cleanup only runs when you choose items and confirm moving them to the Recycle Bin."
		};
	}

	internal static List<string> GetReleaseNotes()
	{
		return new List<string>
		{
			"v3.0.0 — Calm Carbon Dark & Porcelain Light design system, bundled Geist typography, Lucide vector icons, collapsible navigation rail, interactive Explorer, Analytics growth charts, Developer Artifact intelligence, safe Cleanup review, Global Search (Ctrl+K), guided onboarding, 10-step spotlight tour, and 20 offline help articles. Fully compatible with existing v2.0 reports and settings.ini.",
			"v2.0.0 — Multi-drive monitoring, historical snapshots and trend logging, developer artifact classification, NTFS hard-link-aware duplicate analysis, treemap visualization, quiet hours, notification cooldowns, and portable mode.",
			"v1.0.0 — Initial local-only Windows storage scanner, scheduled low-space notifications, TSV snapshot reporting, and read-only folder inspection."
		};
	}

	private static List<HelpArticle> BuildArticles()
	{
		List<HelpArticle> list = new List<HelpArticle>();

		list.Add(new HelpArticle
		{
			Id = "scan-computer",
			Category = "Getting Started",
			Title = "How do I scan my computer?",
			Summary = "Run a manual read-only scan from the Overview page to refresh folder sizes and detect growth.",
			Body = "Open Overview and click Scan now (or press Ctrl+R to reload an existing report). Storage Watch reads folder and file metadata across your monitored fixed drives without changing any files on disk.\n\nWhen the scan finishes, the dashboard updates drive capacity cards, top growing folders, and your Explorer view. If you want faster refreshes on large drives, you can enable fast scan defaults in Settings.",
			AdvancedNote = "Only one scan runs at a time using a local named mutex (Local\\StorageWatchReport). Cloud-only placeholders and reparse points are skipped so scanning will not accidentally download OneDrive files or loop through junctions.",
			Keywords = new string[] { "scan", "refresh", "run", "first scan", "start", "overview", "fast scan" },
			RelatedTourId = "first-scan"
		});

		list.Add(new HelpArticle
		{
			Id = "disk-filling-up",
			Category = "Measurements",
			Title = "Why is my disk filling up?",
			Summary = "Use Analytics growth trends and Explorer sorting to spot what changed recently.",
			Body = "Open Analytics to compare your free-space history over time and see whether usage is climbing steadily or dropped suddenly after a single download, backup, or build.\n\nNext, open Explorer and sort by Delta (growth since your previous snapshot) or Size. Common culprits include Downloads, video recordings, game libraries, browser caches, package manager caches, virtual machine disks, and build output folders such as node_modules or bin/obj.",
			AdvancedNote = "Scheduled checks also log free-space samples over time and compare against your configured sudden-drop threshold (default 5 GiB) and low-space warning threshold (default 15%).",
			Keywords = new string[] { "full", "disk", "space", "growth", "delta", "filling", "free space", "sudden drop" },
			RelatedTourId = "compare-snapshots"
		});

		list.Add(new HelpArticle
		{
			Id = "allocated-space",
			Category = "Measurements",
			Title = "What is allocated space?",
			Summary = "Allocated space is the actual disk space reserved on the volume, which can differ from logical file size.",
			Body = "Every file has two sizes: its logical size (the exact number of bytes of content inside the file) and its allocated size (the space the filesystem actually assigns on disk).\n\nSmall files often take slightly more allocated space because NTFS stores them in fixed clusters. Conversely, sparse files, NTFS-compressed files, and cloud-only placeholder files can take significantly less allocated space than their logical size suggests.",
			AdvancedNote = "Storage Watch tracks allocated bytes on NTFS volumes using Windows file metadata so reclaim estimates reflect real free space rather than theoretical byte counts.",
			Keywords = new string[] { "allocated", "logical", "size", "ntfs", "cluster", "sparse", "compressed", "size on disk" },
			RelatedTourId = "disk-measurements"
		});

		list.Add(new HelpArticle
		{
			Id = "hard-links",
			Category = "Measurements",
			Title = "What are hard links?",
			Summary = "Hard links are multiple folder paths that point to the exact same file data on disk.",
			Body = "On NTFS drives, two or more paths can refer to the same underlying file data. File Explorer may list each path with the full file size, even though the data is only stored once on the drive.\n\nPackage managers such as pnpm and certain Windows system folders use hard links to save disk space. Removing just one hard link does not free space until the very last link pointing to that data is deleted.",
			AdvancedNote = "Storage Watch checks volume file IDs to avoid double-counting hard-linked files in duplicate analysis and labels hard-link-only groups clearly so you do not delete links expecting space back.",
			Keywords = new string[] { "hard link", "hardlink", "ntfs", "pnpm", "volume file id", "shared", "reclaim" },
			RelatedTourId = "disk-measurements"
		});

		list.Add(new HelpArticle
		{
			Id = "folder-totals-differ",
			Category = "Measurements",
			Title = "Why do folder totals sometimes differ?",
			Summary = "Totals can differ between tools because of permissions, exclusions, junctions, hard links, and snapshots.",
			Body = "It is normal for Storage Watch, Windows File Explorer, and other disk utilities to show slightly different numbers for the same folder. Common reasons include:\n\n1. Protected OS folders where standard (non-admin) scans cannot read metadata.\n2. Reparse points, symlinks, and directory junctions, which Storage Watch skips to prevent double-counting.\n3. Cloud-only placeholder files that occupy little or no local disk space.\n4. Hard links shared across folders.\n5. Timing differences when files change while a scan is running.",
			AdvancedNote = "Check the skipped-items counter in your scan summary if a folder looks smaller than expected. Running as a standard limited user is recommended for safety.",
			Keywords = new string[] { "differ", "mismatch", "total", "explorer", "skipped", "permissions", "junction", "symlink", "accuracy" },
			RelatedTourId = "disk-measurements"
		});

		list.Add(new HelpArticle
		{
			Id = "developer-artifacts",
			Category = "Developer & Duplicates",
			Title = "What are developer artifacts?",
			Summary = "Build outputs, dependency folders, and package caches created by development tools.",
			Body = "Developer tools generate large temporary directories as you build and run projects. Open the Developer page to inspect detected folders grouped by ecosystem and safety classification:\n\n- Regenerable: Safe to recreate from lockfiles or source code (for example node_modules or build output folders).\n- Possibly regenerable: May take time or network access to rebuild.\n- Shared cache: Used across multiple projects at once (for example global package caches).\n- Application-managed: Best cleaned through the owning tool's own command.\n- Review required / Protected: Virtual disks, databases, or folders containing state you should verify manually.",
			AdvancedNote = "Storage Watch never auto-cleans developer artifacts. When an official CLI cleanup command exists for an ecosystem, the detail view displays it for you to review.",
			Keywords = new string[] { "developer", "artifact", "build", "cache", "sdk", "bin", "obj", "target", "dist", "venv", "gradle" },
			RelatedTourId = "dev-storage"
		});

		list.Add(new HelpArticle
		{
			Id = "node-modules-regenerate",
			Category = "Developer & Duplicates",
			Title = "Can node_modules be regenerated?",
			Summary = "Usually yes, as long as the project still has its package.json and lockfile.",
			Body = "In standard JavaScript and TypeScript projects, node_modules holds downloaded packages that match your package.json and lockfile (package-lock.json, pnpm-lock.yaml, or yarn.lock). If you remove an inactive project's node_modules, you can restore it later with npm install, pnpm install, or yarn install.\n\nBefore cleaning a folder, make sure you do not rely on unversioned local edits inside node_modules and note that reinstalling requires internet access (unless your package manager has a warm local cache).",
			AdvancedNote = "If you use pnpm, many files inside node_modules are hard-linked to the global pnpm store, so deleting a single project's node_modules may reclaim less disk space than its logical size.",
			Keywords = new string[] { "node_modules", "npm", "pnpm", "yarn", "javascript", "regenerate", "reinstall", "lockfile" },
			RelatedTourId = "dev-storage"
		});

		list.Add(new HelpArticle
		{
			Id = "docker-storage",
			Category = "Developer & Duplicates",
			Title = "Why is Docker using so much storage?",
			Summary = "Docker stores images, containers, volumes, and build caches inside virtual disk files.",
			Body = "Docker Desktop on Windows commonly stores its data inside large virtual disk files (.vhdx) managed through WSL 2 or Hyper-V. Even after removing containers, unused images, dangling layers, and build caches can keep those virtual disks large.\n\nStorage Watch classifies .vhdx, .vdi, and .vmdk files as Protected so you never accidentally delete an active virtual disk. To free Docker space safely, use Docker Desktop's built-in cleanup controls or run docker system df / docker system prune from your terminal after checking what is in use.",
			AdvancedNote = "After pruning inside Docker, WSL 2 virtual disks may not shrink immediately on the host NTFS drive until Windows compacts the VHDX or sparse VHD mode is enabled.",
			Keywords = new string[] { "docker", "vhdx", "wsl", "container", "image", "volume", "virtual disk", "protected" },
			RelatedTourId = "dev-storage"
		});

		list.Add(new HelpArticle
		{
			Id = "identify-duplicates",
			Category = "Developer & Duplicates",
			Title = "How do I identify duplicate files?",
			Summary = "Find byte-for-byte identical copies while excluding hard links and cloud placeholders.",
			Body = "Open the Duplicates page to scan a selected folder for identical files. Storage Watch first groups files by size and only computes content hashes when two or more files share the same size, which keeps scans fast and avoids reading unique files unnecessarily.\n\nFor every duplicate group, review the file paths, modified dates, and reclaimable estimate before deciding whether to keep all copies or move extras to the Recycle Bin.",
			AdvancedNote = "Cloud-only placeholder files are skipped so duplicate detection will not trigger downloads. Paths sharing the same NTFS volume file ID are flagged as hard links rather than distinct copies.",
			Keywords = new string[] { "duplicate", "identical", "copy", "hash", "reclaim", "same file", "hard link" },
			RelatedTourId = "duplicates"
		});

		list.Add(new HelpArticle
		{
			Id = "exclude-folder",
			Category = "Monitoring & Alerts",
			Title = "How do I exclude a folder?",
			Summary = "Add paths to your exclusion list in Settings to skip them during future scans.",
			Body = "Open Settings and locate the Excluded Folders section. Add any local folder path you want Storage Watch to skip, such as huge game directories, archival backups, or network-synced folders you already manage elsewhere.\n\nExcluded folders are saved in settings.ini and respected by both manual and scheduled scans. Removing an entry from the list brings it back into the next scan.",
			AdvancedNote = "Exclusions only hide paths from scanning and reporting; they do not restrict permissions or alter files on disk. You can also choose which fixed drives are monitored using Settings or monitored-drives.txt.",
			Keywords = new string[] { "exclude", "ignore", "skip", "folder", "path", "settings", "monitored drives" },
			RelatedTourId = "alerts"
		});

		list.Add(new HelpArticle
		{
			Id = "scheduled-monitoring",
			Category = "Monitoring & Alerts",
			Title = "How does scheduled monitoring work?",
			Summary = "A lightweight daily Windows Task Scheduler check records free space and runs periodic snapshots.",
			Body = "When scheduled monitoring is enabled, Storage Watch registers a per-user Windows Task Scheduler job that runs silently with /check once per day at your preferred hour (10:00 AM by default).\n\nThe task runs under your normal limited Windows account without requiring administrator rights. It records free space history, runs a full folder snapshot on your chosen interval (default every 7 days), and only shows a notification if a threshold is crossed.",
			AdvancedNote = "The scheduled task name follows the pattern StorageWatch-<your Windows user SID>. You can enable or disable it from Settings or by running schedule.ps1 -Mode Enable or -Mode Disable.",
			Keywords = new string[] { "schedule", "scheduled", "monitoring", "background", "task scheduler", "daily", "interval", "check" },
			RelatedTourId = "alerts"
		});

		list.Add(new HelpArticle
		{
			Id = "disable-notifications",
			Category = "Monitoring & Alerts",
			Title = "How do I disable notifications?",
			Summary = "Use quiet hours, adjust cooldowns, raise thresholds, or pause monitoring in Settings.",
			Body = "If notifications are appearing too often, open Settings and adjust your alert controls:\n\n- Enable Quiet Hours (for example 22:00 to 07:00) to silence alerts overnight.\n- Increase Notification Cooldown Days (default 7 days) so repeated warnings wait longer before notifying again.\n- Lower the Low Space Warning threshold (default 15%) or raise Sudden Drop threshold (default 5 GiB).\n- Turn off Scheduled Monitoring completely if you only want manual scans when you open the app.",
			AdvancedNote = "Windows Focus Assist / Do Not Disturb settings also suppress toast and tray notifications globally without changing your Storage Watch preferences.",
			Keywords = new string[] { "notification", "alert", "toast", "quiet hours", "mute", "disable", "cooldown", "silence" },
			RelatedTourId = "alerts"
		});

		list.Add(new HelpArticle
		{
			Id = "auto-delete",
			Category = "Safety & Cleanup",
			Title = "Does Storage Watch delete anything automatically?",
			Summary = "No. Storage Watch never deletes or moves any file without your explicit confirmation.",
			Body = "Storage Watch is strictly read-only during scanning, scheduled checks, analytics, and duplicate analysis. It will never silently remove caches, old downloads, duplicates, or project folders in the background.\n\nEven when you open Cleanup and select items yourself, every action shows a confirmation preview first and sends selected items to the Windows Recycle Bin instead of permanently erasing them.",
			AdvancedNote = "Protected file types (including .vhdx, .vdi, .vmdk, .sqlite, .sqlite3, .db, .mdf, and .ldf) are safeguarded against accidental cleanup.",
			Keywords = new string[] { "delete", "automatic", "auto", "safe", "safety", "read-only", "recycle bin", "confirm" },
			RelatedTourId = "safe-cleanup"
		});

		list.Add(new HelpArticle
		{
			Id = "restore-recycled",
			Category = "Safety & Cleanup",
			Title = "How do I restore recycled files?",
			Summary = "Open the Windows Recycle Bin, right-click the item, and choose Restore.",
			Body = "When you confirm a cleanup action in Storage Watch, files and folders are sent to the Windows Recycle Bin rather than permanently deleted.\n\nTo recover an item, open the Recycle Bin from your desktop or File Explorer, find the item (you can sort by Date Deleted), right-click it, and click Restore. Windows returns it to its original path immediately.",
			AdvancedNote = "If a single folder is larger than your drive's Recycle Bin quota, Windows may warn you or refuse to hold it in the Recycle Bin. Always keep backups of irreplaceable work before cleaning up.",
			Keywords = new string[] { "restore", "undo", "recover", "recycle bin", "deleted", "mistake", "safe cleanup" },
			RelatedTourId = "safe-cleanup"
		});

		list.Add(new HelpArticle
		{
			Id = "where-reports-stored",
			Category = "Data & Preferences",
			Title = "Where are my reports stored?",
			Summary = "Reports and settings live locally in %LocalAppData%\\StorageWatch\\Reports (or a portable Reports folder).",
			Body = "By default, Storage Watch keeps all snapshots, history logs, notices, and settings inside:\n\n%LocalAppData%\\StorageWatch\\Reports\n\nCommon files in that folder include settings.ini, previous.tsv, status.txt, monitored-drives.txt, and your free-space history log. If you run in portable mode (by placing an empty StorageWatch.portable file next to StorageWatch.exe), everything is stored in a Reports subfolder right beside the executable instead.",
			AdvancedNote = "You can open the report folder directly from Settings. Report files are plain text (TSV/INI) and can be inspected, backed up, or deleted at any time.",
			Keywords = new string[] { "reports", "storage", "location", "path", "localappdata", "portable", "settings.ini", "tsv", "files" },
			RelatedTourId = ""
		});

		list.Add(new HelpArticle
		{
			Id = "change-theme",
			Category = "Data & Preferences",
			Title = "How do I change the application theme?",
			Summary = "Switch between System, Porcelain Light, and Carbon Dark in Settings or the top title bar.",
			Body = "Open Settings and choose your preferred appearance under Theme: System (matches Windows automatically), Light (Porcelain Light), or Dark (Carbon Dark). You can also toggle quickly from the theme button in the top bar.\n\nIf you prefer fewer visual transitions, enable Reduced Motion in Settings. Storage Watch also respects Windows High Contrast themes automatically.",
			AdvancedNote = "Theme preference is stored in settings.ini under ThemeMode and stays synchronized with Windows personalisation changes when set to System.",
			Keywords = new string[] { "theme", "dark", "light", "system", "carbon", "porcelain", "appearance", "high contrast", "reduced motion" },
			RelatedTourId = "main-tour"
		});

		list.Add(new HelpArticle
		{
			Id = "replay-onboarding",
			Category = "Getting Started",
			Title = "How do I replay onboarding?",
			Summary = "Launch the welcome walkthrough or any interactive spotlight tour from Help or Settings.",
			Body = "You can replay the full 10-step guided tour or any shorter contextual tour at any time:\n\n1. Open Help (press F1) and pick Guided Tours.\n2. Or open Settings and select Replay onboarding or Replay guided tour.\n\nReplaying onboarding or a tutorial never resets your scans, history logs, exclusions, or cleanup roots.",
			AdvancedNote = "Tour completion flags are stored in settings.ini (OnboardingCompleted, TourCompleted, CompletedTutorials) so you can dismiss them permanently or revisit them whenever needed.",
			Keywords = new string[] { "onboarding", "replay", "tour", "tutorial", "walkthrough", "guide", "welcome", "help" },
			RelatedTourId = "main-tour"
		});

		list.Add(new HelpArticle
		{
			Id = "migrate-reports",
			Category = "Getting Started",
			Title = "How do I migrate existing reports?",
			Summary = "Storage Watch v3.0 reads v2.0 reports automatically and preserves all history and settings.",
			Body = "Upgrading from Storage Watch v2.0 to v3.0 requires no manual conversion. When v3.0 starts, it automatically detects existing files in %LocalAppData%\\StorageWatch\\Reports (or your portable Reports folder), loads your settings.ini, and migrates legacy status.txt free-space entries into the new history log without deleting the original file.\n\nTo move reports to a new PC or switch to portable mode, close Storage Watch and copy the entire Reports folder to the new location.",
			AdvancedNote = "New v3.0 keys (such as ThemeMode, SidebarExpanded, and CompletedTutorials) are written in a backward-compatible format inside settings.ini.",
			Keywords = new string[] { "migrate", "upgrade", "v2", "v3", "existing", "reports", "import", "backup", "portable", "status.txt" },
			RelatedTourId = "main-tour"
		});

		list.Add(new HelpArticle
		{
			Id = "disable-monitoring",
			Category = "Monitoring & Alerts",
			Title = "How do I disable monitoring?",
			Summary = "Turn off scheduled background checks in Settings or via schedule.ps1 without uninstalling.",
			Body = "To pause automatic background checks while keeping the app and your historical reports intact:\n\n1. Open Settings and turn off Scheduled Monitoring.\n2. Or run PowerShell: .\\schedule.ps1 -Mode Disable\n\nOnce disabled, Storage Watch only scans when you click Scan now manually. You can re-enable scheduled checks whenever you like.",
			AdvancedNote = "You can also limit which drives are checked by updating your monitored drives list so secondary or external drives are ignored during checks.",
			Keywords = new string[] { "disable", "stop", "pause", "monitoring", "background", "schedule.ps1", "task" },
			RelatedTourId = "alerts"
		});

		list.Add(new HelpArticle
		{
			Id = "uninstall",
			Category = "Data & Preferences",
			Title = "How do I uninstall Storage Watch?",
			Summary = "Disable the scheduled task, remove the executable folder, and optionally delete your local reports.",
			Body = "Storage Watch leaves no system drivers, browser extensions, or background Windows services behind. To remove it cleanly:\n\n1. Close Storage Watch (including the system tray icon if enabled).\n2. Disable or remove the scheduled task named StorageWatch-<your user SID> via Settings or Task Scheduler.\n3. Delete the folder containing StorageWatch.exe.\n4. Optionally delete %LocalAppData%\\StorageWatch if you also want to erase saved reports and settings.",
			AdvancedNote = "In portable mode, all reports and settings live inside the Reports subfolder next to StorageWatch.exe, so deleting that single application folder removes everything.",
			Keywords = new string[] { "uninstall", "remove", "delete app", "cleanup app", "task scheduler", "localappdata", "portable" },
			RelatedTourId = ""
		});

		return list;
	}
}
