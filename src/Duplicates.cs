using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

internal sealed class DuplicateEntry
{
	public string Path;
	public long LogicalBytes;
	public long AllocatedBytes;
	public DateTime LastWriteUtc;
	public bool IsHardLinkShared;
	public string VolumeFileId;
}

internal sealed class DuplicateGroup
{
	public string HashHex;
	public long FileSize;
	public List<DuplicateEntry> Entries = new List<DuplicateEntry>();
	public int DistinctCopyCount;
	public int HardLinkPathCount;
	public long ReclaimableEstimate;
}

internal sealed class DuplicateReport
{
	public string Root;
	public int FilesScanned;
	public int FilesSkipped;
	public int CloudPlaceholdersSkipped;
	public List<DuplicateGroup> Groups = new List<DuplicateGroup>();
	public long TotalReclaimableEstimate;
	public int HardLinkOnlyGroups;
}

internal static class Duplicates
{
	const int MAX_DEPTH = 256;
	const uint ATTR_DIRECTORY = 16;
	const uint ATTR_REPARSE_POINT = 1024;
	const uint ATTR_CLOUD_MASK = 0x400000 | 0x40000 | 0x1000;
	const uint ATTR_COMPRESSED_OR_SPARSE = 512 | 2048;

	const uint GENERIC_READ = 0x80000000;
	const uint FILE_READ_ATTRIBUTES = 0x80;
	const uint FILE_SHARE_ALL = 7; // Read | Write | Delete
	const uint OPEN_EXISTING = 3;
	const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;
	const uint FILE_FLAG_SEQUENTIAL_SCAN = 0x08000000;

	const int FIND_EX_INFO_BASIC = 1;
	const int ERROR_FILE_NOT_FOUND = 2;
	const int ERROR_NO_MORE_FILES = 18;

	const int FILE_BASIC_INFO = 0;
	const int FILE_STANDARD_INFO = 1;
	const int FILE_COMPRESSION_INFO = 8;
	const int FILE_ID_INFO = 18;

	const int PARTIAL_CHUNK_BYTES = 64 * 1024;
	const int FULL_BUFFER_BYTES = 128 * 1024;

	static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);

	[StructLayout(LayoutKind.Sequential)]
	struct FileTimePair
	{
		public uint Low;
		public uint High;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	struct FindData
	{
		public uint Attributes;
		public FileTimePair Created;
		public FileTimePair Access;
		public FileTimePair Write;
		public uint SizeHigh;
		public uint SizeLow;
		public uint Reserved0;
		public uint Reserved1;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string FileName;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
		public string AlternateFileName;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct BasicInfo
	{
		public long CreationTime;
		public long LastAccessTime;
		public long LastWriteTime;
		public long ChangeTime;
		public uint FileAttributes;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct StandardInfo
	{
		public long AllocationSize;
		public long EndOfFile;
		public uint NumberOfLinks;
		public byte DeletePending;
		public byte Directory;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct CompressionInfo
	{
		public long CompressedFileSize;
		public long Flags;
	}

	[StructLayout(LayoutKind.Sequential)]
	struct FileIdInfo : IEquatable<FileIdInfo>
	{
		public ulong VolumeSerialNumber;
		public ulong FileIdLow;
		public ulong FileIdHigh;

		public bool Equals(FileIdInfo other)
		{
			return VolumeSerialNumber == other.VolumeSerialNumber
				&& FileIdLow == other.FileIdLow
				&& FileIdHigh == other.FileIdHigh;
		}

		public override bool Equals(object obj)
		{
			if (!(obj is FileIdInfo))
			{
				return false;
			}
			return Equals((FileIdInfo)obj);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = VolumeSerialNumber.GetHashCode();
				hash = (hash * 397) ^ FileIdLow.GetHashCode();
				hash = (hash * 397) ^ FileIdHigh.GetHashCode();
				return hash;
			}
		}

		public string ToKey()
		{
			return string.Format(
				"{0:x16}:{1:x16}:{2:x16}",
				VolumeSerialNumber,
				FileIdHigh,
				FileIdLow);
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	static extern IntPtr FindFirstFileEx(
		string lpFileName,
		int fInfoLevelId,
		out FindData lpFindFileData,
		int fSearchOp,
		IntPtr lpSearchFilter,
		int dwAdditionalFlags);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	static extern bool FindNextFile(IntPtr hFindFile, out FindData lpFindFileData);

	[DllImport("kernel32.dll")]
	static extern bool FindClose(IntPtr hFindFile);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	static extern SafeFileHandle CreateFile(
		string lpFileName,
		uint dwDesiredAccess,
		uint dwShareMode,
		IntPtr lpSecurityAttributes,
		uint dwCreationDisposition,
		uint dwFlagsAndAttributes,
		IntPtr hTemplateFile);

	[DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
	static extern bool ReadBasicInfo(SafeFileHandle hFile, int infoClass, out BasicInfo info, int bufferSize);

	[DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
	static extern bool ReadStandardInfo(SafeFileHandle hFile, int infoClass, out StandardInfo info, int bufferSize);

	[DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
	static extern bool ReadCompressionInfo(SafeFileHandle hFile, int infoClass, out CompressionInfo info, int bufferSize);

	[DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
	static extern bool ReadFileIdInfo(SafeFileHandle hFile, int infoClass, out FileIdInfo info, int bufferSize);

	sealed class WalkFrame
	{
		public string Path;
		public int Depth;

		public WalkFrame(string path, int depth)
		{
			Path = path;
			Depth = depth;
		}
	}

	sealed class Candidate
	{
		public string Path;
		public long Size;
		public uint Attributes;
		public DateTime LastWriteUtc;
	}

	sealed class PhysicalFile
	{
		public Candidate Representative;
		public string IdentityKey;
		public List<DuplicateEntry> Entries = new List<DuplicateEntry>();
		public string PartialHash;
		public string FullHash;
	}

	internal static DuplicateReport Find(
		string rootPath,
		long minSizeBytes,
		CancellationToken token,
		Action<string> statusCallback, Settings settings = null)
	{
		if (string.IsNullOrEmpty(rootPath))
		{
			throw new ArgumentException("Root path is required.", "rootPath");
		}

		string normalizedRoot = NormalizeRoot(rootPath);
        if (settings != null && settings.IsExcluded(normalizedRoot))
            throw new IOException("This folder is excluded in Settings.");
		long threshold = Math.Max(1L, minSizeBytes);

		DuplicateReport report = new DuplicateReport();
		report.Root = normalizedRoot;

		// Stage 1: Safe Win32 enumeration with long-path prefix support.
		Dictionary<long, List<Candidate>> bySize = EnumerateCandidates(
			normalizedRoot,
			threshold,
			report,
			token,
			statusCallback, settings);

		// Stage 2: Discard size buckets with fewer than 2 paths.
		List<KeyValuePair<long, List<Candidate>>> sizeGroups = new List<KeyValuePair<long, List<Candidate>>>();
		foreach (KeyValuePair<long, List<Candidate>> kv in bySize)
		{
			token.ThrowIfCancellationRequested();
			if (kv.Value.Count >= 2)
			{
				sizeGroups.Add(kv);
			}
		}

		// Sort largest first so early progress updates cover high-impact files.
		sizeGroups.Sort(CompareSizeGroupsDescending);

		byte[] buffer = new byte[FULL_BUFFER_BYTES];
		int processedGroups = 0;

		foreach (KeyValuePair<long, List<Candidate>> sizeGroup in sizeGroups)
		{
			token.ThrowIfCancellationRequested();
			processedGroups++;
			if (statusCallback != null && (processedGroups == 1 || processedGroups % 64 == 0))
			{
				statusCallback(string.Format(
					"Comparing size group {0} of {1} ({2} bytes)...",
					processedGroups,
					sizeGroups.Count,
					sizeGroup.Key));
			}

			long fileSize = sizeGroup.Key;
			List<Candidate> candidates = sizeGroup.Value;

			// Stage 3: Deduplicate hard links via FileIdInfo (18).
			List<PhysicalFile> physicalFiles = GroupByPhysicalIdentity(candidates, report, token);
			if (physicalFiles.Count == 0)
			{
				continue;
			}

			// If every scanned path in this size group shares one physical identity,
			// record it as a hard-link-only group with zero reclaimable bytes.
			if (physicalFiles.Count == 1)
			{
				PhysicalFile only = physicalFiles[0];
				if (only.Entries.Count >= 2)
				{
					DuplicateGroup hardLinkGroup = BuildGroup(string.Empty, fileSize, physicalFiles);
					report.Groups.Add(hardLinkGroup);
					report.HardLinkOnlyGroups++;
				}
				continue;
			}

			// Stage 4: Fast partial SHA-256 (first 64 KiB + last 64 KiB for files > 128 KiB).
			bool fullAlreadyHashed = fileSize <= (long)FULL_BUFFER_BYTES;
			Dictionary<string, List<PhysicalFile>> byPartial = new Dictionary<string, List<PhysicalFile>>(StringComparer.Ordinal);

			for (int i = 0; i < physicalFiles.Count; i++)
			{
				token.ThrowIfCancellationRequested();
				PhysicalFile pf = physicalFiles[i];
				string hash = ComputePartialHash(pf.Representative.Path, fileSize, buffer, token);
				if (hash == null)
				{
					report.FilesSkipped++;
					continue;
				}
				pf.PartialHash = hash;
				if (fullAlreadyHashed)
				{
					pf.FullHash = hash;
				}

				List<PhysicalFile> bucket;
				if (!byPartial.TryGetValue(hash, out bucket))
				{
					bucket = new List<PhysicalFile>();
					byPartial.Add(hash, bucket);
				}
				bucket.Add(pf);
			}

			// Stage 5: Full SHA-256 for partial-hash collisions with >= 2 distinct physical identities.
			foreach (KeyValuePair<string, List<PhysicalFile>> partialGroup in byPartial)
			{
				token.ThrowIfCancellationRequested();
				if (partialGroup.Value.Count < 2)
				{
					continue;
				}

				Dictionary<string, List<PhysicalFile>> byFull = new Dictionary<string, List<PhysicalFile>>(StringComparer.Ordinal);
				List<PhysicalFile> collided = partialGroup.Value;

				for (int i = 0; i < collided.Count; i++)
				{
					token.ThrowIfCancellationRequested();
					PhysicalFile pf = collided[i];
					string fullHash = pf.FullHash;
					if (fullHash == null)
					{
						fullHash = ComputeFullHash(pf.Representative.Path, fileSize, buffer, token);
						if (fullHash == null)
						{
							report.FilesSkipped++;
							continue;
						}
						pf.FullHash = fullHash;
					}

					List<PhysicalFile> bucket;
					if (!byFull.TryGetValue(fullHash, out bucket))
					{
						bucket = new List<PhysicalFile>();
						byFull.Add(fullHash, bucket);
					}
					bucket.Add(pf);
				}

				// Stage 6: Build DuplicateGroup entries for verified full-hash matches.
				foreach (KeyValuePair<string, List<PhysicalFile>> fullGroup in byFull)
				{
					token.ThrowIfCancellationRequested();
					if (fullGroup.Value.Count < 2)
					{
						continue;
					}

					DuplicateGroup group = BuildGroup(fullGroup.Key, fileSize, fullGroup.Value);
					report.Groups.Add(group);
					report.TotalReclaimableEstimate += group.ReclaimableEstimate;
					if (group.DistinctCopyCount <= 1 && group.HardLinkPathCount > 0)
					{
						report.HardLinkOnlyGroups++;
					}
				}
			}
		}

		// Sort descending by reclaimable bytes, then file size, then hash.
		report.Groups.Sort(CompareGroupsDescending);

		if (statusCallback != null)
		{
			statusCallback(string.Format(
				"Scan complete: {0} files scanned, {1} duplicate groups found.",
				report.FilesScanned,
				report.Groups.Count));
		}

		return report;
	}

	static string NormalizeRoot(string rootPath)
	{
		string trimmed = rootPath.Trim();
		if (trimmed.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
		{
			trimmed = @"\\" + trimmed.Substring(8);
		}
		else if (trimmed.StartsWith(@"\\?\", StringComparison.Ordinal))
		{
			trimmed = trimmed.Substring(4);
		}
		trimmed = trimmed.TrimEnd('\\');
		return trimmed;
	}

	static string ToExtendedPath(string path)
	{
		if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
		{
			return path;
		}
		if (path.StartsWith(@"\\", StringComparison.Ordinal))
		{
			return @"\\?\UNC\" + path.Substring(2);
		}
		return @"\\?\" + path;
	}

	static Dictionary<long, List<Candidate>> EnumerateCandidates(
		string root,
		long minSizeBytes,
		DuplicateReport report,
		CancellationToken token,
		Action<string> statusCallback, Settings settings = null)
	{
		Dictionary<long, List<Candidate>> bySize = new Dictionary<long, List<Candidate>>();
		Stack<WalkFrame> stack = new Stack<WalkFrame>();
		stack.Push(new WalkFrame(root, 0));

		while (stack.Count > 0)
		{
			token.ThrowIfCancellationRequested();
			WalkFrame frame = stack.Pop();

			FindData data;
			IntPtr handle = FindFirstFileEx(
				ToExtendedPath(frame.Path) + @"\*",
				FIND_EX_INFO_BASIC,
				out data,
				0,
				IntPtr.Zero,
				0);

			if (handle == IntPtr.Zero || handle == INVALID_HANDLE)
			{
				if (Marshal.GetLastWin32Error() != ERROR_FILE_NOT_FOUND)
				{
					report.FilesSkipped++;
				}
				continue;
			}

			try
			{
				do
				{
					token.ThrowIfCancellationRequested();

					if (frame.Depth >= MAX_DEPTH)
					{
						report.FilesSkipped++;
						continue;
					}

					if (data.FileName == "." || data.FileName == "..")
					{
						continue;
					}

					// Check cloud placeholders before reparse points for both files and directories.
					if ((data.Attributes & ATTR_CLOUD_MASK) != 0)
					{
						report.CloudPlaceholdersSkipped++;
						continue;
					}

					if ((data.Attributes & ATTR_REPARSE_POINT) != 0)
					{
						report.FilesSkipped++;
						continue;
					}

					string fullPath = frame.Path + @"\" + data.FileName;

					if ((data.Attributes & ATTR_DIRECTORY) != 0)
					{
						if (settings == null || !settings.IsExcluded(fullPath))
							stack.Push(new WalkFrame(fullPath, frame.Depth + 1));
						continue;
					}

					report.FilesScanned++;
					if (statusCallback != null && (report.FilesScanned == 1 || report.FilesScanned % 2048 == 0))
					{
						statusCallback(string.Format("Enumerating files: {0} scanned...", report.FilesScanned));
					}

					long size = ((long)data.SizeHigh << 32) | data.SizeLow;
					if (size < minSizeBytes)
					{
						continue;
					}

					Candidate candidate = new Candidate();
					candidate.Path = fullPath;
					candidate.Size = size;
					candidate.Attributes = data.Attributes;
					candidate.LastWriteUtc = SafeFileTimeToUtc(data.Write);

					List<Candidate> list;
					if (!bySize.TryGetValue(size, out list))
					{
						list = new List<Candidate>();
						bySize.Add(size, list);
					}
					list.Add(candidate);
				}
				while (FindNextFile(handle, out data));

				if (Marshal.GetLastWin32Error() != ERROR_NO_MORE_FILES)
				{
					report.FilesSkipped++;
				}
			}
			finally
			{
				FindClose(handle);
			}
		}

		return bySize;
	}

	static DateTime SafeFileTimeToUtc(FileTimePair pair)
	{
		long ticks = ((long)pair.High << 32) | pair.Low;
		if (ticks <= 0)
		{
			return DateTime.MinValue;
		}
		try
		{
			return DateTime.FromFileTimeUtc(ticks);
		}
		catch (ArgumentOutOfRangeException)
		{
			return DateTime.MinValue;
		}
	}

	static List<PhysicalFile> GroupByPhysicalIdentity(
		List<Candidate> candidates,
		DuplicateReport report,
		CancellationToken token)
	{
		Dictionary<string, PhysicalFile> byId = new Dictionary<string, PhysicalFile>(StringComparer.Ordinal);
		List<PhysicalFile> ordered = new List<PhysicalFile>();

		for (int i = 0; i < candidates.Count; i++)
		{
			token.ThrowIfCancellationRequested();
			Candidate candidate = candidates[i];

			long allocatedBytes;
			bool isHardLinkShared;
			string identityKey;

			if (!TryReadFileMetadata(candidate, out allocatedBytes, out isHardLinkShared, out identityKey))
			{
				report.FilesSkipped++;
				continue;
			}

			DuplicateEntry entry = new DuplicateEntry();
			entry.Path = candidate.Path;
			entry.LogicalBytes = candidate.Size;
			entry.AllocatedBytes = allocatedBytes;
			entry.LastWriteUtc = candidate.LastWriteUtc;
			entry.IsHardLinkShared = isHardLinkShared;
			entry.VolumeFileId = identityKey;

			PhysicalFile existing;
			if (!byId.TryGetValue(identityKey, out existing))
			{
				existing = new PhysicalFile();
				existing.Representative = candidate;
				existing.IdentityKey = identityKey;
				byId.Add(identityKey, existing);
				ordered.Add(existing);
			}
			existing.Entries.Add(entry);
		}

		return ordered;
	}

	static bool TryReadFileMetadata(
		Candidate candidate,
		out long allocatedBytes,
		out bool isHardLinkShared,
		out string identityKey)
	{
		allocatedBytes = -1;
		isHardLinkShared = false;
		identityKey = null;

		// Open metadata only; never write; never follow a substituted final reparse point.
		using (SafeFileHandle handle = CreateFile(
			ToExtendedPath(candidate.Path),
			FILE_READ_ATTRIBUTES,
			FILE_SHARE_ALL,
			IntPtr.Zero,
			OPEN_EXISTING,
			FILE_FLAG_OPEN_REPARSE_POINT,
			IntPtr.Zero))
		{
			if (handle.IsInvalid)
			{
				return false;
			}

			// Re-check attributes on the opened handle to prevent TOCTOU hydration of cloud placeholders or reparse swaps.
			BasicInfo basic;
			if (!ReadBasicInfo(handle, FILE_BASIC_INFO, out basic, Marshal.SizeOf(typeof(BasicInfo)))
				|| (basic.FileAttributes & (ATTR_CLOUD_MASK | ATTR_REPARSE_POINT)) != 0)
			{
				return false;
			}

			StandardInfo std;
			if (!ReadStandardInfo(handle, FILE_STANDARD_INFO, out std, Marshal.SizeOf(typeof(StandardInfo)))
				|| std.Directory != 0
				|| std.EndOfFile != candidate.Size)
			{
				return false;
			}

			allocatedBytes = std.AllocationSize;
			if ((basic.FileAttributes & ATTR_COMPRESSED_OR_SPARSE) != 0)
			{
				CompressionInfo comp;
				if (ReadCompressionInfo(handle, FILE_COMPRESSION_INFO, out comp, Marshal.SizeOf(typeof(CompressionInfo))))
				{
					allocatedBytes = comp.CompressedFileSize;
				}
			}

			isHardLinkShared = std.NumberOfLinks > 1;

			FileIdInfo id;
			if (ReadFileIdInfo(handle, FILE_ID_INFO, out id, Marshal.SizeOf(typeof(FileIdInfo))))
			{
				identityKey = id.ToKey();
				return true;
			}

			// If the filesystem cannot report FileIdInfo and the file has multiple links,
			// skip it rather than risk reporting hard links as reclaimable duplicates.
			if (isHardLinkShared)
			{
				return false;
			}

			identityKey = "path:" + candidate.Path.ToLowerInvariant();
			return true;
		}
	}

	static FileStream OpenReadOnly(string path, int bufferSize)
	{
		SafeFileHandle handle = CreateFile(
			ToExtendedPath(path),
			GENERIC_READ,
			FILE_SHARE_ALL,
			IntPtr.Zero,
			OPEN_EXISTING,
			FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_SEQUENTIAL_SCAN,
			IntPtr.Zero);

		if (handle.IsInvalid)
		{
			int err = Marshal.GetLastWin32Error();
			handle.Dispose();
			throw new IOException("Unable to open file for reading (Win32 error " + err + ").", err);
		}

		// Re-check attributes on the opened handle before reading bytes to prevent TOCTOU cloud hydration or reparse swaps.
		BasicInfo basic;
		if (!ReadBasicInfo(handle, FILE_BASIC_INFO, out basic, Marshal.SizeOf(typeof(BasicInfo)))
			|| (basic.FileAttributes & (ATTR_CLOUD_MASK | ATTR_REPARSE_POINT)) != 0)
		{
			handle.Dispose();
			throw new IOException("Skipped cloud placeholder or reparse point.");
		}

		return new FileStream(handle, FileAccess.Read, bufferSize, false);
	}

	static string ComputePartialHash(string path, long fileSize, byte[] buffer, CancellationToken token)
	{
		try
		{
			using (FileStream stream = OpenReadOnly(path, PARTIAL_CHUNK_BYTES))
			using (SHA256 sha = SHA256.Create())
			{
				if (stream.Length != fileSize)
				{
					return null;
				}
				if (fileSize <= (long)FULL_BUFFER_BYTES)
				{
					long readTotal = HashStreamRemaining(stream, sha, buffer, token);
					if (readTotal != fileSize)
					{
						return null;
					}
				}
				else
				{
					if (!HashExactBytes(stream, sha, buffer, PARTIAL_CHUNK_BYTES, token))
					{
						return null;
					}
					if (stream.Length != fileSize)
					{
						return null;
					}
					stream.Seek(fileSize - PARTIAL_CHUNK_BYTES, SeekOrigin.Begin);
					if (!HashExactBytes(stream, sha, buffer, PARTIAL_CHUNK_BYTES, token))
					{
						return null;
					}
				}

				sha.TransformFinalBlock(new byte[0], 0, 0);
				return ToLowerHex(sha.Hash);
			}
		}
		catch (IOException)
		{
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return null;
		}
		catch (NotSupportedException)
		{
			return null;
		}
	}

	static string ComputeFullHash(string path, long fileSize, byte[] buffer, CancellationToken token)
	{
		try
		{
			using (FileStream stream = OpenReadOnly(path, FULL_BUFFER_BYTES))
			using (SHA256 sha = SHA256.Create())
			{
				if (stream.Length != fileSize)
				{
					return null;
				}
				long readTotal = HashStreamRemaining(stream, sha, buffer, token);
				if (readTotal != fileSize)
				{
					return null;
				}
				sha.TransformFinalBlock(new byte[0], 0, 0);
				return ToLowerHex(sha.Hash);
			}
		}
		catch (IOException)
		{
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			return null;
		}
		catch (NotSupportedException)
		{
			return null;
		}
	}

	static bool HashExactBytes(FileStream stream, SHA256 sha, byte[] buffer, int count, CancellationToken token)
	{
		int remaining = count;
		while (remaining > 0)
		{
			token.ThrowIfCancellationRequested();
			int toRead = remaining < buffer.Length ? remaining : buffer.Length;
			int read = stream.Read(buffer, 0, toRead);
			if (read <= 0)
			{
				return false;
			}
			sha.TransformBlock(buffer, 0, read, null, 0);
			remaining -= read;
		}
		return true;
	}

	static long HashStreamRemaining(FileStream stream, SHA256 sha, byte[] buffer, CancellationToken token)
	{
		long totalRead = 0;
		int read;
		while (true)
		{
			token.ThrowIfCancellationRequested();
			read = stream.Read(buffer, 0, buffer.Length);
			if (read <= 0)
			{
				break;
			}
			sha.TransformBlock(buffer, 0, read, null, 0);
			totalRead += read;
		}
		return totalRead;
	}

	static DuplicateGroup BuildGroup(string hashHex, long fileSize, List<PhysicalFile> physicalFiles)
	{
		DuplicateGroup group = new DuplicateGroup();
		group.HashHex = hashHex;
		group.FileSize = fileSize;
		group.DistinctCopyCount = physicalFiles.Count;

		long totalAllocated = 0;
		long maxAllocated = 0;
		for (int i = 0; i < physicalFiles.Count; i++)
		{
			List<DuplicateEntry> entries = physicalFiles[i].Entries;
			long copyBytes = fileSize;
			if (entries.Count > 0 && entries[0].AllocatedBytes >= 0)
			{
				copyBytes = entries[0].AllocatedBytes;
			}
			totalAllocated += copyBytes;
			if (i == 0 || copyBytes > maxAllocated)
			{
				maxAllocated = copyBytes;
			}
			for (int j = 0; j < entries.Count; j++)
			{
				group.Entries.Add(entries[j]);
			}
		}

		group.Entries.Sort(CompareEntriesByPath);
		group.HardLinkPathCount = Math.Max(0, group.Entries.Count - group.DistinctCopyCount);
		group.ReclaimableEstimate = physicalFiles.Count > 1 ? Math.Max(0L, totalAllocated - maxAllocated) : 0L;
		return group;
	}

	static string ToLowerHex(byte[] bytes)
	{
		StringBuilder sb = new StringBuilder(bytes.Length * 2);
		for (int i = 0; i < bytes.Length; i++)
		{
			sb.Append(bytes[i].ToString("x2"));
		}
		return sb.ToString();
	}

	static int CompareSizeGroupsDescending(KeyValuePair<long, List<Candidate>> a, KeyValuePair<long, List<Candidate>> b)
	{
		return b.Key.CompareTo(a.Key);
	}

	static int CompareEntriesByPath(DuplicateEntry a, DuplicateEntry b)
	{
		return StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
	}

	static int CompareGroupsDescending(DuplicateGroup a, DuplicateGroup b)
	{
		int cmp = b.ReclaimableEstimate.CompareTo(a.ReclaimableEstimate);
		if (cmp != 0)
		{
			return cmp;
		}
		cmp = b.FileSize.CompareTo(a.FileSize);
		if (cmp != 0)
		{
			return cmp;
		}
		return StringComparer.Ordinal.Compare(a.HashHex, b.HashHex);
	}
}
