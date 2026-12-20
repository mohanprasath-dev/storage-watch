using System;
using System.Collections.Generic;

// Offline help knowledge base, glossary, keyboard shortcuts, privacy summary, release notes,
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
	internal string ActionPage;
	internal string ActionLabel;
}

internal sealed class GlossaryTerm
{
	internal string Key;
	internal string Term;
	internal string ShortDefinition;
	internal string Details;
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
	private static readonly string[] CategoryOrder = new string[]
	{
		"Getting started",
		"Freeing up storage",
		"Understanding scan results",
		"Developer storage",
		"Duplicate files",
		"Automatic monitoring",
		"Privacy and safety",
		"Troubleshooting",
		"Keyboard shortcuts"
	};

	private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"what", "which", "where", "did", "when", "who", "up", "will", "be",
		"does", "in", "on", "of", "a", "an", "my", "the", "is", "are",
		"do", "i", "to", "for", "how", "why", "can", "and", "or", "it",
		"me", "that", "this", "with", "from", "if", "about", "into",
		"get", "any", "some", "there", "their", "your", "should", "would", "could", "at"
	};

	private static readonly List<HelpArticle> Articles = BuildArticles();
	private static readonly List<GlossaryTerm> Glossary = BuildGlossary();
	private static readonly Dictionary<string, string[]> SearchSynonyms = BuildSearchSynonyms();

	internal static string GetDisplayVersion()
	{
		try
		{
			System.Reflection.Assembly asm = typeof(HelpContent).Assembly;
			object[] attrs = asm.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
			if (attrs != null && attrs.Length > 0)
			{
				System.Reflection.AssemblyInformationalVersionAttribute info = attrs[0] as System.Reflection.AssemblyInformationalVersionAttribute;
				if (info != null && !string.IsNullOrEmpty(info.InformationalVersion))
				{
					string v = info.InformationalVersion.Trim();
					if (v.Length > 0)
						return v;
				}
			}
			Version ver = asm.GetName().Version;
			if (ver != null)
				return ver.Major.ToString() + "." + ver.Minor.ToString() + "." + ver.Build.ToString();
		}
		catch
		{
		}
		return "3.0.0";
	}

	internal static List<HelpArticle> GetArticles()
	{
		return new List<HelpArticle>(Articles);
	}

	internal static List<GlossaryTerm> GetGlossary()
	{
		return new List<GlossaryTerm>(Glossary);
	}

	internal static string GetTopicIdForPage(string pageKey)
	{
		if (string.IsNullOrEmpty(pageKey))
			return "scan-computer";

		string key = pageKey.Trim().ToLowerInvariant();
		if (key == "overview" || key == "dashboard")
			return "scan-computer";
		if (key == "explorer")
			return "find-large-files";
		if (key == "analytics")
			return "disk-filling-up";
		if (key == "developer")
			return "developer-artifacts";
		if (key == "duplicates")
			return "identify-duplicates";
		if (key == "cleanup")
			return "auto-delete";
		if (key == "history")
			return "where-reports-stored";
		if (key == "settings")
			return "scheduled-monitoring";
		if (key == "help")
			return "replay-onboarding";

		return "scan-computer";
	}

	internal static List<HelpArticle> Search(string query)
	{
		if (string.IsNullOrEmpty(query) || query.Trim().Length == 0)
			return new List<HelpArticle>(Articles);

		string needle = query.Trim().TrimEnd('?', '!', '.');
		string normalizedPhrase = NormalizePhrase(needle);
		List<string> expandedNeedles = ExpandSynonyms(needle, normalizedPhrase);
		string[] tokens = SplitTokens(needle);

		List<HelpArticle> scoredArticles = new List<HelpArticle>();
		List<int> scores = new List<int>();

		for (int i = 0; i < Articles.Count; i++)
		{
			HelpArticle a = Articles[i];
			int score = ScoreArticle(a, needle, normalizedPhrase, expandedNeedles, tokens);
			if (score > 0)
			{
				scoredArticles.Add(a);
				scores.Add(score);
			}
		}

		// Stable sort descending by relevance score
		for (int i = 0; i < scores.Count - 1; i++)
		{
			int best = i;
			for (int j = i + 1; j < scores.Count; j++)
			{
				if (scores[j] > scores[best])
					best = j;
			}
			if (best != i)
			{
				int tmpScore = scores[i];
				scores[i] = scores[best];
				scores[best] = tmpScore;

				HelpArticle tmpArticle = scoredArticles[i];
				scoredArticles[i] = scoredArticles[best];
				scoredArticles[best] = tmpArticle;
			}
		}

		return scoredArticles;
	}

	private static string NormalizePhrase(string text)
	{
		if (string.IsNullOrEmpty(text))
			return string.Empty;
		char[] seps = new char[] { ' ', '\t', '-', '/', ',', '.', '?', '!', ':', ';', '(', ')', '\'', '"' };
		string[] parts = text.Split(seps, StringSplitOptions.RemoveEmptyEntries);
		return string.Join(" ", parts).ToLowerInvariant();
	}

	private static List<string> ExpandSynonyms(string needle, string normalizedPhrase)
	{
		List<string> terms = new List<string>();
		string lower = needle.ToLowerInvariant();
		foreach (KeyValuePair<string, string[]> entry in SearchSynonyms)
		{
			if (ContainsWordBoundary(lower, entry.Key) || ContainsWordBoundary(normalizedPhrase, entry.Key))
			{
				string[] mapped = entry.Value;
				for (int i = 0; i < mapped.Length; i++)
				{
					if (!terms.Contains(mapped[i]))
						terms.Add(mapped[i]);
				}
			}
		}
		return terms;
	}

	private static string[] SplitTokens(string needle)
	{
		char[] seps = new char[] { ' ', '\t', '-', '/', ',', '.', '?', '!', ':', ';', '(', ')', '\'', '"' };
		string[] raw = needle.Split(seps, StringSplitOptions.RemoveEmptyEntries);
		List<string> keep = new List<string>();
		for (int i = 0; i < raw.Length; i++)
		{
			string t = raw[i].Trim();
			if (t.Length < 2)
				continue;
			string low = t.ToLowerInvariant();
			if (StopWords.Contains(low))
				continue;
			if (!keep.Contains(low))
				keep.Add(low);
		}
		return keep.ToArray();
	}

	private static int ScoreArticle(HelpArticle article, string needle, string normalizedPhrase, List<string> expandedNeedles, string[] tokens)
	{
		int score = 0;

		if (needle.Length >= 2)
		{
			if (ContainsWordBoundary(article.Title, needle)) score += 90;
			if (ContainsKeywordBoundary(article, needle)) score += 80;
			if (ContainsWordBoundary(article.Summary, needle)) score += 55;
			if (ContainsWordBoundary(article.Category, needle)) score += 35;
			if (ContainsWordBoundary(article.Body, needle)) score += 25;
		}
		if (normalizedPhrase.Length >= 2 && !string.Equals(normalizedPhrase, needle, StringComparison.OrdinalIgnoreCase))
		{
			if (ContainsWordBoundary(article.Title, normalizedPhrase)) score += 70;
			if (ContainsKeywordBoundary(article, normalizedPhrase)) score += 65;
			if (ContainsWordBoundary(article.Summary, normalizedPhrase)) score += 40;
		}

		for (int i = 0; i < expandedNeedles.Count; i++)
		{
			string syn = expandedNeedles[i];
			if (ContainsWordBoundary(article.Title, syn)) score += 32;
			if (ContainsKeywordBoundary(article, syn)) score += 30;
			if (ContainsWordBoundary(article.Summary, syn)) score += 18;
			if (ContainsWordBoundary(article.Body, syn)) score += 10;
		}

		// Ranked partial-token fallback with word-boundary matching so stopword collisions never pollute results.
		if (tokens.Length > 0)
		{
			int matched = 0;
			int tokenScore = 0;
			for (int i = 0; i < tokens.Length; i++)
			{
				string tok = tokens[i];
				bool hit = false;
				if (ContainsWordBoundary(article.Title, tok)) { tokenScore += 22; hit = true; }
				if (ContainsKeywordBoundary(article, tok)) { tokenScore += 20; hit = true; }
				if (ContainsWordBoundary(article.Summary, tok)) { tokenScore += 12; hit = true; }
				if (ContainsWordBoundary(article.Category, tok)) { tokenScore += 8; hit = true; }
				if (ContainsWordBoundary(article.Body, tok)) { tokenScore += 5; hit = true; }
				if (ContainsWordBoundary(article.AdvancedNote, tok)) { tokenScore += 2; hit = true; }
				if (hit)
					matched++;
			}

			if (matched > 0)
			{
				if (matched == tokens.Length && tokens.Length >= 2)
					tokenScore += 28 * matched;
				else if (tokens.Length >= 2)
					tokenScore = (tokenScore * matched) / tokens.Length;
				score += tokenScore;
			}
		}

		return score;
	}

	private static bool ContainsKeywordBoundary(HelpArticle article, string needle)
	{
		if (article.Keywords == null || string.IsNullOrEmpty(needle))
			return false;
		for (int i = 0; i < article.Keywords.Length; i++)
		{
			if (ContainsWordBoundary(article.Keywords[i], needle))
				return true;
		}
		return false;
	}

	private static bool ContainsWordBoundary(string source, string needle)
	{
		if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(needle))
			return false;
		int startIndex = 0;
		while (startIndex <= source.Length - needle.Length)
		{
			int idx = source.IndexOf(needle, startIndex, StringComparison.OrdinalIgnoreCase);
			if (idx < 0)
				return false;

			bool leftOk = true;
			if (idx > 0 && IsWordChar(needle[0]))
				leftOk = !IsWordChar(source[idx - 1]);

			int end = idx + needle.Length;
			bool rightOk = true;
			if (end < source.Length && IsWordChar(needle[needle.Length - 1]))
				rightOk = !IsWordChar(source[end]);

			if (leftOk && rightOk)
				return true;

			startIndex = idx + 1;
		}
		return false;
	}

	private static bool IsWordChar(char c)
	{
		return char.IsLetterOrDigit(c) || c == '_';
	}

	internal static List<string> GetCategories()
	{
		List<string> present = new List<string>();
		for (int i = 0; i < CategoryOrder.Length; i++)
		{
			string ordered = CategoryOrder[i];
			for (int j = 0; j < Articles.Count; j++)
			{
				if (string.Equals(Articles[j].Category, ordered, StringComparison.OrdinalIgnoreCase))
				{
					present.Add(ordered);
					break;
				}
			}
		}

		// Preserve any unexpected future category at the end
		for (int i = 0; i < Articles.Count; i++)
		{
			string cat = Articles[i].Category;
			if (!string.IsNullOrEmpty(cat) && !present.Contains(cat))
				present.Add(cat);
		}
		return present;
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
			new ShortcutEntry { Keys = "F1", Action = "Open contextual help for the current screen", Category = "Help" },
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
			"Stays on your PC: All scans, history, and settings stay 100% local and offline with zero cloud uploads or telemetry.",
			"Monitoring never deletes: Background checks and manual scans are strictly read-only and never modify or remove your files.",
			"Cleanup requires permission: Nothing is ever deleted automatically. Cleanup only moves items you explicitly confirm to the Recycle Bin.",
			"Change anytime: Adjust monitored drives, exclusions, alerts, or disable scheduled checks whenever you like in Settings."
		};
	}

	internal static List<string> GetReleaseNotes()
	{
		return new List<string>
		{
			"v" + GetDisplayVersion() + " — Calm Carbon Dark & Porcelain Light design system, bundled Geist typography, Lucide vector icons, collapsible navigation rail, Explore storage, Storage trends growth charts, Developer files intelligence, safe Review cleanup, Global Search (Ctrl+K), guided onboarding, 10-step spotlight tour, everyday help search, glossary, and contextual F1 help. Fully compatible with existing v2.0 reports and settings.ini.",
			"v2.0.0 — Multi-drive monitoring, historical snapshots and trend logging, developer artifact classification, NTFS hard-link-aware duplicate analysis, treemap visualization, quiet hours, notification cooldowns, and portable mode.",
			"v1.0.0 — Initial local-only Windows storage scanner, scheduled low-space notifications, TSV snapshot reporting, and read-only folder inspection."
		};
	}

	private static Dictionary<string, string[]> BuildSearchSynonyms()
	{
		Dictionary<string, string[]> map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
		map["disk full"] = new string[] { "disk full", "filling", "free space", "low storage", "sudden drop" };
		map["drive full"] = new string[] { "disk full", "drive full", "filling", "free space", "low storage" };
		map["c drive"] = new string[] { "c drive", "disk full", "filling", "free space", "low storage", "large files" };
		map["low storage"] = new string[] { "disk full", "filling", "free space", "low-space", "warning" };
		map["out of space"] = new string[] { "disk full", "free space", "cleanup", "large files" };
		map["running out"] = new string[] { "disk full", "free space", "filling", "cleanup" };
		map["taking up"] = new string[] { "taking up space", "large files", "biggest", "heavy", "explorer", "downloads" };
		map["taking up space"] = new string[] { "taking up space", "large files", "biggest", "heavy", "downloads" };
		map["remove junk"] = new string[] { "cleanup", "recycle bin", "cache", "developer artifact", "safe cleanup" };
		map["clean up"] = new string[] { "cleanup", "recycle bin", "safe cleanup", "cache" };
		map["clear cache"] = new string[] { "cache", "developer artifact", "node_modules", "cleanup" };
		map["free space"] = new string[] { "free space", "disk full", "cleanup", "large files", "reclaim" };
		map["free up"] = new string[] { "free up space", "cleanup", "safest", "recycle bin", "large files" };
		map["free up space"] = new string[] { "free up space", "cleanup", "safest", "recycle bin" };
		map["safe to review"] = new string[] { "safe to review", "cleanup", "eligible", "recycle bin", "safest" };
		map["large files"] = new string[] { "large files", "biggest", "heavy", "explorer", "downloads" };
		map["large folders"] = new string[] { "large folders", "large files", "biggest", "explorer", "folder size" };
		map["big files"] = new string[] { "large files", "biggest", "explorer", "downloads" };
		map["big folders"] = new string[] { "large folders", "biggest", "explorer", "filling" };
		map["downloads"] = new string[] { "downloads", "large files", "filling", "cleanup" };
		map["cache"] = new string[] { "cache", "developer artifact", "node_modules", "docker" };
		map["duplicates"] = new string[] { "duplicate", "duplicates", "identical", "copy", "same file" };
		map["duplicate files"] = new string[] { "duplicate", "duplicates", "identical", "copy", "same file" };
		map["same files"] = new string[] { "duplicate", "identical", "copy" };
		map["slow scan"] = new string[] { "slow", "fast scan", "exclude", "performance", "taking long" };
		map["taking long"] = new string[] { "slow", "fast scan", "exclude", "performance" };
		map["storage increasing"] = new string[] { "growth", "filling", "delta", "snapshot", "forecast" };
		map["growing fast"] = new string[] { "growth", "filling", "delta", "sudden drop" };
		map["space decrease"] = new string[] { "sudden drop", "decrease", "growth", "filling", "delta" };
		map["decrease"] = new string[] { "sudden drop", "decrease", "growth", "delta" };
		map["turn off notifications"] = new string[] { "disable", "notification", "mute", "quiet hours", "silence" };
		map["stop alerts"] = new string[] { "disable", "notification", "mute", "quiet hours", "monitoring" };
		map["mute alerts"] = new string[] { "disable", "notification", "quiet hours", "cooldown" };
		map["stop monitoring"] = new string[] { "stop monitoring", "pause monitoring", "disable", "pause", "background" };
		map["pause monitoring"] = new string[] { "stop monitoring", "pause monitoring", "disable", "pause" };
		map["scan time"] = new string[] { "scan time", "change time", "preferred hour", "daily", "schedule", "scheduled" };
		map["change time"] = new string[] { "scan time", "change time", "preferred hour", "daily", "schedule" };
		map["change the scan time"] = new string[] { "scan time", "change time", "preferred hour", "daily", "schedule" };
		map["undo cleanup"] = new string[] { "undo cleanup", "restore", "recover", "recycle bin", "mistake" };
		map["undo delete"] = new string[] { "undo cleanup", "restore", "recover", "recycle bin", "mistake" };
		map["get files back"] = new string[] { "restore", "recover", "recycle bin" };
		map["deleted automatically"] = new string[] { "deleted automatically", "auto-delete", "automatic", "never deletes", "read-only" };
		map["delete automatically"] = new string[] { "deleted automatically", "auto-delete", "automatic", "never deletes", "read-only" };
		map["size mismatch"] = new string[] { "differ", "mismatch", "explorer", "allocated" };
		map["where reports"] = new string[] { "reports", "location", "localappdata", "path" };
		return map;
	}

	private static List<GlossaryTerm> BuildGlossary()
	{
		return new List<GlossaryTerm>
		{
			new GlossaryTerm
			{
				Key = "logical-size",
				Term = "Logical size",
				ShortDefinition = "The exact number of bytes of content inside a file, before filesystem rules.",
				Details = "This is the plain file size you normally expect from a download or document. Because of NTFS clusters, compression, sparse regions, or cloud placeholders, logical size can differ from the space actually occupied on your drive."
			},
			new GlossaryTerm
			{
				Key = "allocated-size",
				Term = "Allocated size",
				ShortDefinition = "The actual disk space reserved for a file on the drive.",
				Details = "NTFS stores files in fixed-size blocks called clusters. A tiny text file can occupy a full cluster, while compressed or sparse files can occupy far less space than their logical size. Allocated size best reflects real disk usage."
			},
			new GlossaryTerm
			{
				Key = "shared-allocation",
				Term = "Shared allocation",
				ShortDefinition = "Disk space referenced by more than one path or folder at the same time.",
				Details = "When multiple paths share the same underlying data (such as NTFS hard links or package manager stores), adding each path's size together overstates how much space is truly used and how much deleting one copy would free."
			},
			new GlossaryTerm
			{
				Key = "hard-links",
				Term = "Hard links",
				ShortDefinition = "Multiple file paths that point to the exact same file data on disk.",
				Details = "Used heavily by pnpm and Windows system folders to avoid duplicating identical files. Removing one hard link leaves the data intact and frees no space until the final link to that file is removed."
			},
			new GlossaryTerm
			{
				Key = "sparse-files",
				Term = "Sparse files",
				ShortDefinition = "Large files where empty regions take almost no real disk space.",
				Details = "Virtual machines, databases, and torrent clients often create sparse files that report a large logical size while only writing real data where needed. NTFS leaves the empty regions unallocated."
			},
			new GlossaryTerm
			{
				Key = "compressed-files",
				Term = "Compressed files",
				ShortDefinition = "Files transparently shrunk by Windows NTFS compression to use less space.",
				Details = "Compressed files keep their full logical size when opened by apps, but their allocated size on disk is smaller. Deleting them frees only their smaller compressed size."
			},
			new GlossaryTerm
			{
				Key = "cloud-placeholders",
				Term = "Cloud placeholders",
				ShortDefinition = "Online-only files (such as OneDrive) that show in folders without using local space.",
				Details = "Storage Watch skips downloading cloud placeholders during scans and duplicate checks so checking your storage never eats internet bandwidth or unexpectedly fills your drive."
			},
			new GlossaryTerm
			{
				Key = "unknown-allocation",
				Term = "Unknown allocation",
				ShortDefinition = "Space that could not be inspected directly due to permissions or skipped items.",
				Details = "Standard (non-admin) scans intentionally skip protected Windows folders, junctions, and locked items. Any gap between total volume used space and scanned folder totals appears as unmeasured or skipped space."
			},
			new GlossaryTerm
			{
				Key = "recoverable-storage",
				Term = "Potentially recoverable storage",
				ShortDefinition = "Estimated space you may get back after reviewing eligible items.",
				Details = "This estimate accounts for shared links and allocated sizes where possible. Actual freed space can still vary if files are hard-linked, compressed, or still referenced by an application."
			},
			new GlossaryTerm
			{
				Key = "storage-growth",
				Term = "Storage growth",
				ShortDefinition = "How much more disk space a drive or folder is using compared to an earlier snapshot.",
				Details = "Comparing growth (delta) helps distinguish normal long-term accumulation from sudden spikes caused by a large download, recording, update, or build output folder."
			},
			new GlossaryTerm
			{
				Key = "snapshot",
				Term = "Snapshot",
				ShortDefinition = "A saved local record of folder and drive sizes taken at a specific moment.",
				Details = "Storage Watch stores plain-text snapshots locally in your Reports folder so you can compare changes over time without re-scanning older states or sending data anywhere."
			},
			new GlossaryTerm
			{
				Key = "forecast",
				Term = "Forecast",
				ShortDefinition = "A rough estimate of how soon a drive could fill up based on recent usage trends.",
				Details = "Forecasts extrapolate your recorded free-space history. Treat them as an early heads-up rather than an exact date — deleting large files or pausing big downloads changes the trend immediately."
			},
			new GlossaryTerm
			{
				Key = "gib-vs-gb",
				Term = "GiB (vs Windows GB)",
				ShortDefinition = "Binary gigabytes (1,024-based), which match what Windows displays as \"GB\".",
				Details = "Drive packaging uses decimal GB (1,000,000,000 bytes), while Windows calculates capacity in binary multiples (1,073,741,824 bytes) and still labels them \"GB\". Storage Watch uses the exact label \"GiB\" (gibibyte) so figures match File Explorer consistently."
			}
		};
	}

	private static List<HelpArticle> BuildArticles()
	{
		List<HelpArticle> list = new List<HelpArticle>();

		// --- Getting started ---
		list.Add(new HelpArticle
		{
			Id = "scan-computer",
			Category = "Getting started",
			Title = "How do I scan my computer?",
			Summary = "Run a quick read-only scan from Dashboard to see where your space is going.",
			Body = "Open Dashboard and click Scan now (or press Ctrl+R to reload your latest saved report). Storage Watch reads folder and file metadata across your selected drives without changing, moving, or uploading any files.\n\nWhen the scan finishes, Dashboard updates your drive cards, largest folders, and Explore storage view automatically.",
			AdvancedNote = "Only one scan runs at a time using a local named mutex (Local\\StorageWatchReport). Cloud-only placeholders and reparse points are skipped so scanning will not download OneDrive files or loop through junctions.",
			Keywords = new string[] { "scan", "refresh", "run", "first scan", "start", "dashboard", "overview", "getting started" },
			RelatedTourId = "find-filling",
			ActionPage = "Overview",
			ActionLabel = "Open Dashboard"
		});

		list.Add(new HelpArticle
		{
			Id = "replay-onboarding",
			Category = "Getting started",
			Title = "How do I replay onboarding or start a guided tour?",
			Summary = "Revisit the welcome setup or launch a short spotlight guide anytime.",
			Body = "You can replay the full 10-step guided tour or any shorter task-focused tour whenever you like:\n\n1. Open Help & tutorials (press F1) and select Interactive tours.\n2. Or open Settings and choose Replay welcome setup or Start guided tour.\n\nReplaying onboarding or a tutorial never resets your scans, history logs, exclusions, or cleanup selections.",
			AdvancedNote = "Tour completion flags are saved locally in settings.ini (OnboardingCompleted, TourCompleted, CompletedTutorials).",
			Keywords = new string[] { "onboarding", "replay", "tour", "tutorial", "walkthrough", "guide", "welcome", "help" },
			RelatedTourId = "main-tour",
			ActionPage = "",
			ActionLabel = "Start guided tour"
		});

		list.Add(new HelpArticle
		{
			Id = "migrate-reports",
			Category = "Getting started",
			Title = "How do I keep or migrate existing v2 reports?",
			Summary = "Storage Watch v3 reads v2 reports automatically and preserves all history and settings.",
			Body = "Upgrading from Storage Watch v2.0 to v3.0 requires no manual conversion. When v3.0 starts, it automatically detects existing files in %LocalAppData%\\StorageWatch\\Reports (or your portable Reports folder), loads settings.ini, and preserves your historical logs.\n\nTo move reports to another PC or switch to portable mode, close Storage Watch and copy the entire Reports folder to the new location.",
			AdvancedNote = "New v3.0 keys (such as ThemeMode, SidebarExpanded, and CompletedTutorials) are written in a backward-compatible format inside settings.ini.",
			Keywords = new string[] { "migrate", "upgrade", "v2", "v3", "existing", "reports", "import", "backup", "portable", "status.txt" },
			RelatedTourId = "main-tour",
			ActionPage = "History",
			ActionLabel = "Open Storage history"
		});

		// --- Freeing up storage ---
		list.Add(new HelpArticle
		{
			Id = "find-large-files",
			Category = "Freeing up storage",
			Title = "How do I find large files and folders?",
			Summary = "Sort folders by size in Explore storage to spot Downloads, videos, and backups quickly.",
			Body = "Open Explore storage and sort by Size to see the heaviest folders first. Click into any folder to drill down step by step without running a new scan.\n\nCommon everyday space users include Downloads, screen recordings, phone backups, game libraries, browser caches, and old installers.",
			AdvancedNote = "Press Ctrl+F inside Explore storage to filter quickly by folder name or path fragment.",
			Keywords = new string[] { "large files", "large folders", "big files", "big folders", "taking up space", "heavy", "downloads", "videos", "installers", "free space", "free up", "explorer", "folder size", "what is taking up space" },
			RelatedTourId = "large-files",
			ActionPage = "Explorer",
			ActionLabel = "Open Explore storage"
		});

		list.Add(new HelpArticle
		{
			Id = "free-up-space-safely",
			Category = "Freeing up storage",
			Title = "What is the safest way to remove junk and free space?",
			Summary = "Review eligible items in Review cleanup first, then confirm sending them to the Recycle Bin.",
			Body = "Open Review cleanup to browse items flagged as eligible for removal — such as regenerable build outputs or selected folders you review yourself. Check each item's path and size estimate before confirming.\n\nEvery action moves items to the Windows Recycle Bin instead of permanently erasing them, so you can change your mind and restore them later. For Downloads or personal media, always skim inside the folder first before removing.",
			AdvancedNote = "Storage Watch marks protected file extensions (.vhdx, .vdi, .vmdk, .sqlite, .sqlite3, .db, .mdf, .ldf) so virtual disks and databases cannot be accidentally cleaned.",
			Keywords = new string[] { "remove junk", "cleanup", "clean up", "free space", "free up", "free up space", "safe to review", "safest", "eligible", "disk full", "low storage", "cache", "downloads", "temporary" },
			RelatedTourId = "safe-cleanup",
			ActionPage = "Cleanup",
			ActionLabel = "Open Review cleanup"
		});

		list.Add(new HelpArticle
		{
			Id = "restore-recycled",
			Category = "Freeing up storage",
			Title = "How do I restore recycled files?",
			Summary = "Open the Windows Recycle Bin, right-click the item, and choose Restore.",
			Body = "When you confirm a cleanup action in Storage Watch, files and folders are sent to the Windows Recycle Bin rather than permanently deleted.\n\nTo recover an item, open the Recycle Bin from your desktop or File Explorer, sort by Date Deleted if helpful, right-click the item, and click Restore. Windows returns it to its original location immediately.",
			AdvancedNote = "If a single folder exceeds your drive's Recycle Bin size limit, Windows may warn you before holding it. Keep backups of irreplaceable work before cleaning up.",
			Keywords = new string[] { "restore", "undo", "undo cleanup", "undo delete", "recover", "recycle bin", "deleted", "mistake", "safe cleanup" },
			RelatedTourId = "safe-cleanup",
			ActionPage = "Cleanup",
			ActionLabel = "Open Review cleanup"
		});

		// --- Understanding scan results ---
		list.Add(new HelpArticle
		{
			Id = "disk-filling-up",
			Category = "Understanding scan results",
			Title = "Why is my disk full or storage increasing?",
			Summary = "Use Storage trends growth charts and folder deltas to spot what changed recently.",
			Body = "Open Storage trends to look at your free-space history over time and see whether usage is climbing gradually or dropped sharply after a recent download, update, or build.\n\nThen open Explore storage and sort by Delta (growth since your previous snapshot). Common culprits include Downloads, video recordings, game updates, browser caches, package caches, virtual machine disks, and build output folders such as node_modules or bin/obj.",
			AdvancedNote = "Scheduled checks log free-space samples over time and alert against your sudden-drop threshold (default 5 GiB) and low-space warning threshold (default 15%).",
			Keywords = new string[] { "full", "disk full", "drive full", "c drive", "low storage", "storage increasing", "growth", "delta", "filling", "free space", "sudden drop", "decrease", "running out", "forecast" },
			RelatedTourId = "compare-snapshots",
			ActionPage = "Analytics",
			ActionLabel = "Open Storage trends"
		});

		list.Add(new HelpArticle
		{
			Id = "allocated-space",
			Category = "Understanding scan results",
			Title = "What is allocated size vs logical size?",
			Summary = "Allocated size is the real space reserved on disk, which can differ from logical file size.",
			Body = "Every file has two measurements: its logical size (the exact bytes of content inside the file) and its allocated size (the space Windows actually reserves on the drive).\n\nVery small files can take slightly more allocated space due to fixed NTFS clusters. Sparse files, NTFS-compressed files, and online-only cloud placeholders take significantly less allocated space than their logical size suggests.",
			AdvancedNote = "Check the Glossary tab for quick definitions of logical size, allocated size, sparse files, compressed files, and cloud placeholders.",
			Keywords = new string[] { "allocated", "logical", "size", "ntfs", "cluster", "sparse", "compressed", "size on disk", "cloud placeholder" },
			RelatedTourId = "compare-snapshots",
			ActionPage = "Explorer",
			ActionLabel = "Open Explore storage"
		});

		list.Add(new HelpArticle
		{
			Id = "hard-links",
			Category = "Understanding scan results",
			Title = "What are hard links and shared allocation?",
			Summary = "Hard links are multiple folder paths pointing to the exact same file data on disk.",
			Body = "On NTFS drives, two or more paths can point to the exact same underlying file data. File Explorer may show the full file size on every path, even though the data is stored only once.\n\nPackage managers such as pnpm and certain Windows folders use hard links to save space. Deleting just one hard link does not free disk space until the very last link to that data is removed.",
			AdvancedNote = "Storage Watch compares NTFS volume file IDs so hard-linked copies are flagged clearly instead of double-counted in duplicate reclaim estimates.",
			Keywords = new string[] { "hard link", "hardlink", "ntfs", "pnpm", "volume file id", "shared allocation", "shared", "reclaim" },
			RelatedTourId = "duplicates",
			ActionPage = "Duplicates",
			ActionLabel = "Open Find duplicates"
		});

		list.Add(new HelpArticle
		{
			Id = "folder-totals-differ",
			Category = "Understanding scan results",
			Title = "Why do folder totals sometimes differ from File Explorer?",
			Summary = "Differences come from permissions, exclusions, junctions, hard links, and scan timing.",
			Body = "It is normal for Storage Watch, File Explorer, and other utilities to report slightly different totals for the same folder. Common reasons include:\n\n1. Protected OS folders where standard (non-admin) scans cannot read metadata.\n2. Reparse points, symlinks, and directory junctions skipped to prevent double-counting.\n3. Cloud-only placeholders using little or no local disk space.\n4. Hard links shared across folders.\n5. Files created or changed while a scan was running.",
			AdvancedNote = "Check the skipped-items counter in your scan summary if a folder appears smaller than expected. Running as a standard limited user is recommended for safety.",
			Keywords = new string[] { "differ", "mismatch", "total", "explorer", "skipped", "permissions", "junction", "symlink", "unknown allocation", "accuracy" },
			RelatedTourId = "compare-snapshots",
			ActionPage = "Explorer",
			ActionLabel = "Open Explore storage"
		});

		// --- Developer storage ---
		list.Add(new HelpArticle
		{
			Id = "developer-artifacts",
			Category = "Developer storage",
			Title = "What are developer artifacts and caches?",
			Summary = "Build outputs, dependency folders, and package caches created by development tools.",
			Body = "Development tools create large generated folders as you build and test projects. Open Developer files to see them grouped by ecosystem and safety level:\n\n- Regenerable: Safe to recreate from lockfiles or source code (such as node_modules or build output folders).\n- Possibly regenerable: Can take extra time or internet access to rebuild.\n- Shared cache: Shared across multiple projects (such as global package caches).\n- Application-managed: Best cleaned using the owning tool's built-in command.\n- Review required / Protected: Virtual disks, databases, or stateful files you should check manually.",
			AdvancedNote = "Storage Watch never auto-cleans developer artifacts. When an official CLI cleanup command exists, the detail panel displays it for you to review.",
			Keywords = new string[] { "developer", "artifact", "build", "cache", "sdk", "bin", "obj", "target", "dist", "venv", "gradle", "clear cache" },
			RelatedTourId = "dev-storage",
			ActionPage = "Developer",
			ActionLabel = "Open Developer files"
		});

		list.Add(new HelpArticle
		{
			Id = "node-modules-regenerate",
			Category = "Developer storage",
			Title = "Can node_modules be regenerated?",
			Summary = "Usually yes, as long as the project still has its package.json and lockfile.",
			Body = "In standard JavaScript and TypeScript projects, node_modules stores downloaded packages described by package.json and your lockfile (package-lock.json, pnpm-lock.yaml, or yarn.lock). Removing an inactive project's node_modules lets you reclaim space and restore it later with npm install, pnpm install, or yarn install.\n\nBefore removing it, ensure you have no unversioned local edits inside node_modules and note that reinstalling needs internet access unless cached locally.",
			AdvancedNote = "With pnpm, many files inside node_modules are hard-linked to the global pnpm store, so deleting one project folder may free less real space than its logical size.",
			Keywords = new string[] { "node_modules", "npm", "pnpm", "yarn", "javascript", "regenerate", "reinstall", "lockfile", "cache" },
			RelatedTourId = "dev-storage",
			ActionPage = "Developer",
			ActionLabel = "Open Developer files"
		});

		list.Add(new HelpArticle
		{
			Id = "docker-storage",
			Category = "Developer storage",
			Title = "Why is Docker using so much storage?",
			Summary = "Docker stores images, containers, volumes, and build caches inside virtual disk files.",
			Body = "Docker Desktop on Windows commonly stores its data inside large virtual disk files (.vhdx) managed through WSL 2 or Hyper-V. Even after removing containers, unused images and build caches can keep those files large.\n\nStorage Watch classifies .vhdx, .vdi, and .vmdk files as Protected so you never delete an active virtual disk by mistake. Use Docker Desktop's built-in cleanup tools or run docker system df / docker system prune after checking what is in use.",
			AdvancedNote = "After pruning inside Docker, WSL 2 virtual disks may not shrink on the host NTFS drive until Windows compacts the VHDX or sparse VHD mode is enabled.",
			Keywords = new string[] { "docker", "vhdx", "wsl", "container", "image", "volume", "virtual disk", "protected", "cache" },
			RelatedTourId = "dev-storage",
			ActionPage = "Developer",
			ActionLabel = "Open Developer files"
		});

		// --- Duplicate files ---
		list.Add(new HelpArticle
		{
			Id = "identify-duplicates",
			Category = "Duplicate files",
			Title = "How do I find and review duplicate files?",
			Summary = "Spot identical copies while safely ignoring cloud placeholders and flagging hard links.",
			Body = "Open Find duplicates and pick a folder to check. Storage Watch groups files by size first and computes content hashes only when two or more files match in size, keeping scans quick.\n\nFor each group, compare the file paths, modified dates, and reclaimable estimate before deciding whether to keep every copy or move extras to the Recycle Bin.",
			AdvancedNote = "Cloud-only placeholder files are skipped so checks do not download online files. Paths sharing an NTFS volume file ID are labeled as hard links rather than distinct copies.",
			Keywords = new string[] { "duplicate", "duplicates", "duplicate files", "identical", "copy", "hash", "reclaim", "same file", "hard link", "free up" },
			RelatedTourId = "duplicates",
			ActionPage = "Duplicates",
			ActionLabel = "Open Find duplicates"
		});

		// --- Automatic monitoring ---
		list.Add(new HelpArticle
		{
			Id = "scheduled-monitoring",
			Category = "Automatic monitoring",
			Title = "How do I set up or change automatic monitoring and scan time?",
			Summary = "A lightweight daily free-space check runs alongside periodic folder scans.",
			Body = "When automatic monitoring is enabled, Storage Watch keeps a per-user Windows Task Scheduler job that runs silently once per day at your preferred hour (10:00 AM by default). To change the scan time, open Settings → Monitoring, pick a new hour, and click Enable task.\n\n- Daily free-space check: Lightweight check that records available space and watches for sudden drops.\n- Detailed folder scan: Runs on your chosen interval (default every 7 days) to update folder history.\n- User-initiated cleanup: Never automatic — files are only removed when you review and confirm.",
			AdvancedNote = "The task runs under your normal user account with no administrator privileges required. Storage Watch creates a per-user task name (StorageWatch-<SID>) and reuses any existing compatible task in place. You can also manage it via schedule.ps1 -Mode Enable / -Mode Disable.",
			Keywords = new string[] { "schedule", "scheduled", "monitoring", "automatic", "background", "task scheduler", "daily", "interval", "check", "scan time", "change time", "preferred hour", "hour" },
			RelatedTourId = "alerts",
			ActionPage = "Settings",
			ActionLabel = "Open monitoring settings"
		});

		list.Add(new HelpArticle
		{
			Id = "disable-notifications",
			Category = "Automatic monitoring",
			Title = "How do I turn off or reduce notifications?",
			Summary = "Use quiet hours, adjust cooldowns, tune thresholds, or pause monitoring in Settings.",
			Body = "If alerts appear more often than you like, open Settings to adjust them:\n\n- Enable Quiet Hours (default 22:00 to 07:00) to silence alerts overnight.\n- Increase Notification Cooldown Days (default 7 days) so repeated warnings wait longer.\n- Lower Low Space Warning (default 15%) or raise Sudden Drop threshold (default 5 GiB).\n- Turn off Scheduled Monitoring completely if you only want manual scans.",
			AdvancedNote = "Windows Focus Assist / Do Not Disturb also suppresses notifications globally without changing your Storage Watch preferences.",
			Keywords = new string[] { "notification", "turn off notifications", "alert", "toast", "quiet hours", "mute", "disable", "cooldown", "silence", "stop alerts" },
			RelatedTourId = "alerts",
			ActionPage = "Settings",
			ActionLabel = "Open monitoring settings"
		});

		list.Add(new HelpArticle
		{
			Id = "disable-monitoring",
			Category = "Automatic monitoring",
			Title = "How do I pause or disable background monitoring?",
			Summary = "Turn off scheduled checks in Settings without losing your reports or history.",
			Body = "To pause automatic checks while keeping the app and your history intact:\n\n1. Open Settings → Monitoring.\n2. Click Disable task.\n\nOnce disabled, Storage Watch only scans when you click Scan now. You can turn it back on anytime.",
			AdvancedNote = "You can also uncheck specific drives in Settings so external or secondary drives are left out of scheduled checks. Advanced users can pause the task from PowerShell with: .\\schedule.ps1 -Mode Disable",
			Keywords = new string[] { "disable", "stop", "stop monitoring", "pause", "pause monitoring", "monitoring", "background", "schedule.ps1", "task", "automatic" },
			RelatedTourId = "alerts",
			ActionPage = "Settings",
			ActionLabel = "Open monitoring settings"
		});

		// --- Privacy and safety ---
		list.Add(new HelpArticle
		{
			Id = "auto-delete",
			Category = "Privacy and safety",
			Title = "Does Storage Watch delete anything automatically?",
			Summary = "No. Storage Watch never deletes or moves any file without your explicit confirmation.",
			Body = "Scanning, scheduled checks, analytics, and duplicate searches are strictly read-only. Storage Watch will never silently clean caches, Downloads, duplicates, or project folders in the background.\n\nWhen you open Review cleanup and choose items yourself, a confirmation preview is shown first and confirmed items go to the Windows Recycle Bin instead of being permanently erased.",
			AdvancedNote = "All reports and preferences remain strictly offline inside your local Reports folder. There are zero network uploads or telemetry.",
			Keywords = new string[] { "delete", "deleted", "deleted automatically", "auto-delete", "automatic", "automatically", "auto", "safe", "safety", "privacy", "read-only", "recycle bin", "confirm", "offline", "telemetry" },
			RelatedTourId = "safe-cleanup",
			ActionPage = "Cleanup",
			ActionLabel = "Open Review cleanup"
		});

		list.Add(new HelpArticle
		{
			Id = "where-reports-stored",
			Category = "Privacy and safety",
			Title = "Where are my reports and settings stored?",
			Summary = "Everything stays locally in %LocalAppData%\\StorageWatch\\Reports (or a portable folder).",
			Body = "By default, Storage Watch keeps all snapshots, history logs, notices, and settings inside:\n\n%LocalAppData%\\StorageWatch\\Reports\n\nCommon files include settings.ini, previous.tsv, status.txt, monitored-drives.txt, and your free-space history log. In portable mode (an empty StorageWatch.portable file beside StorageWatch.exe), everything stays inside a Reports subfolder next to the executable.",
			AdvancedNote = "You can open the report folder directly from Settings. Report files are plain text (TSV/INI) and can be inspected, backed up, or deleted anytime.",
			Keywords = new string[] { "reports", "where are my reports", "storage", "location", "path", "localappdata", "portable", "settings.ini", "tsv", "history", "files" },
			RelatedTourId = "",
			ActionPage = "History",
			ActionLabel = "Open Storage history"
		});

		// --- Troubleshooting ---
		list.Add(new HelpArticle
		{
			Id = "slow-scan",
			Category = "Troubleshooting",
			Title = "Why is my scan taking a long time?",
			Summary = "Large folders, many small files, or external drives can slow scans — exclusions help.",
			Body = "Scanning time mainly depends on how many individual files live on a drive. Folders with hundreds of thousands of tiny files (such as large archive drives, old build folders, or synced media libraries) take longer to inspect.\n\nTo speed up future scans:\n1. Open Settings and add large rarely-changed folders to Excluded Folders.\n2. Uncheck slow external or backup drives you do not need checked daily.\n3. Let the active scan finish or cancel it cleanly — your previous report stays intact.",
			AdvancedNote = "Scanning runs as a single low-impact pass and skips reparse points and cloud-only placeholders automatically.",
			Keywords = new string[] { "slow", "slow scan", "taking long", "performance", "speed", "hang", "stuck", "exclude", "fast scan", "cpu", "disk" },
			RelatedTourId = "alerts",
			ActionPage = "Settings",
			ActionLabel = "Open monitoring settings"
		});

		list.Add(new HelpArticle
		{
			Id = "exclude-folder",
			Category = "Troubleshooting",
			Title = "How do I exclude a folder from scanning?",
			Summary = "Add paths to Excluded Folders in Settings to skip them in manual and scheduled scans.",
			Body = "Open Settings and locate the Excluded Folders section. Add any local folder path you want Storage Watch to skip, such as huge game libraries, archival backups, or folders managed elsewhere.\n\nExclusions are saved in settings.ini and apply to both manual and scheduled scans. Removing an entry brings that folder back into the next scan.",
			AdvancedNote = "Exclusions only skip paths during scanning and reporting; they never modify permissions or touch files on disk.",
			Keywords = new string[] { "exclude", "ignore", "skip", "folder", "path", "settings", "monitored drives", "slow scan" },
			RelatedTourId = "alerts",
			ActionPage = "Settings",
			ActionLabel = "Open monitoring settings"
		});

		list.Add(new HelpArticle
		{
			Id = "change-theme",
			Category = "Troubleshooting",
			Title = "How do I change the theme or reduce animations?",
			Summary = "Switch between System, Light, and Dark themes or enable Reduced Motion in Settings.",
			Body = "Open Settings and choose System (follows Windows automatically), Light (Porcelain Light), or Dark (Carbon Dark). You can also switch quickly from the top title bar.\n\nIf animations feel distracting, enable Reduced Motion in Settings. Storage Watch also adapts automatically to Windows High Contrast themes.",
			AdvancedNote = "Theme preference is stored in settings.ini under ThemeMode and follows Windows changes automatically when set to System.",
			Keywords = new string[] { "theme", "dark", "light", "system", "carbon", "porcelain", "appearance", "high contrast", "reduced motion", "display" },
			RelatedTourId = "customize",
			ActionPage = "Settings",
			ActionLabel = "Open Settings"
		});

		list.Add(new HelpArticle
		{
			Id = "uninstall",
			Category = "Troubleshooting",
			Title = "How do I uninstall Storage Watch?",
			Summary = "Disable the scheduled task, remove the app folder, and optionally delete saved reports.",
			Body = "Storage Watch leaves no drivers, browser extensions, or Windows services behind. To remove it cleanly:\n\n1. Close Storage Watch (including the system tray icon if enabled).\n2. Open Settings → Monitoring and click Disable task (or disable the per-user Storage Watch job in Windows Task Scheduler).\n3. Delete the folder containing StorageWatch.exe.\n4. Optionally delete %LocalAppData%\\StorageWatch to remove saved reports and settings.",
			AdvancedNote = "The per-user Task Scheduler job uses a name scoped to your Windows user account (StorageWatch-<SID>). In portable mode, all reports and settings stay inside the Reports folder beside StorageWatch.exe, so deleting that folder removes everything.",
			Keywords = new string[] { "uninstall", "remove", "delete app", "cleanup app", "task scheduler", "localappdata", "portable" },
			RelatedTourId = "",
			ActionPage = "Settings",
			ActionLabel = "Open Settings"
		});

		// --- Keyboard shortcuts ---
		list.Add(new HelpArticle
		{
			Id = "keyboard-shortcuts-guide",
			Category = "Keyboard shortcuts",
			Title = "Which keyboard shortcuts can I use?",
			Summary = "Jump between pages, search globally, refresh reports, and open contextual help fast.",
			Body = "Use these quick shortcuts anywhere inside Storage Watch:\n\n- Ctrl+K: Open global search across pages, folders, settings, and help.\n- Ctrl+F: Focus the filter or search box on the current view.\n- Ctrl+R: Refresh the current view or reload the latest report.\n- Ctrl+,: Open Settings.\n- Ctrl+B: Expand or collapse the navigation sidebar.\n- Alt+Left / Alt+Right: Go back or forward.\n- F1: Open contextual help for the current screen.\n- Escape: Close the active dialog, search palette, or guided tour.",
			AdvancedNote = "See the Shortcuts tab for the full visual keycap reference table with live filtering.",
			Keywords = new string[] { "keyboard", "shortcut", "shortcuts", "hotkey", "ctrl+k", "ctrl+f", "ctrl+r", "ctrl+b", "f1", "escape", "navigation" },
			RelatedTourId = "customize",
			ActionPage = "",
			ActionLabel = "Start guided tour"
		});

		return list;
	}
}
