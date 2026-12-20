using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

internal static class Benchmark
{
	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool DeviceIoControl(
		SafeFileHandle hDevice,
		uint dwIoControlCode,
		IntPtr lpInBuffer,
		uint nInBufferSize,
		IntPtr lpOutBuffer,
		uint nOutBufferSize,
		out uint lpBytesReturned,
		IntPtr lpOverlapped);

	private const uint FSCTL_SET_SPARSE = 0x000900C4u;

	private static void Main()
	{
		string root = Path.Combine(Path.GetTempPath(), "sw-bench-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);

		try
		{
			int expectedFiles = BuildWorkloads(root);

			Console.WriteLine("Benchmark root: " + root);
			Console.WriteLine("Synthetic files created: " + expectedFiles);
			Console.WriteLine();
			Console.WriteLine("| Operation | Wall-clock (ms) | Files | Files/sec | Peak Working Set (MB) | Notes |");
			Console.WriteLine("|---|---:|---:|---:|---:|---|");

			MeasureAnalysisDetailed(root);
			MeasureAnalysisFast(root);
			MeasureScanWalk(root, expectedFiles);
			MeasureDuplicatesFind(root);
		}
		finally
		{
			SafeDeleteDirectory(root);
		}
	}

	private static int BuildWorkloads(string root)
	{
		int count = 0;

		// 1. Many small files: 2,000 x 256 B across 20 subfolders
		string smallRoot = Path.Combine(root, "small-files");
		byte[] smallData = new byte[256];
		for (int i = 0; i < smallData.Length; i++)
			smallData[i] = (byte)(i & 0xFF);

		for (int d = 0; d < 20; d++)
		{
			string sub = Path.Combine(smallRoot, "dir-" + d.ToString("D2"));
			Directory.CreateDirectory(sub);
			for (int f = 0; f < 100; f++)
			{
				File.WriteAllBytes(Path.Combine(sub, "f-" + f.ToString("D3") + ".dat"), smallData);
				count++;
			}
		}

		// 2. Deep tree: depth 40
		string deepCurrent = Path.Combine(root, "deep");
		for (int depth = 0; depth < 40; depth++)
		{
			deepCurrent = Path.Combine(deepCurrent, "d" + depth.ToString("D2"));
		}
		Directory.CreateDirectory(deepCurrent);
		File.WriteAllBytes(Path.Combine(deepCurrent, "leaf.txt"), new byte[64]);
		count++;

		// 3. Hard-linked files: 200 hard links to 1 x 64 KiB file
		string hlRoot = Path.Combine(root, "hardlinks");
		Directory.CreateDirectory(hlRoot);
		string hlSource = Path.Combine(hlRoot, "hl-000.bin");
		byte[] hlData = new byte[64 * 1024];
		for (int i = 0; i < hlData.Length; i++)
			hlData[i] = (byte)((i * 7 + 13) % 251);
		File.WriteAllBytes(hlSource, hlData);
		count++;
		for (int i = 1; i < 200; i++)
		{
			string linkPath = Path.Combine(hlRoot, "hl-" + i.ToString("D3") + ".bin");
			if (CreateHardLink(linkPath, hlSource, IntPtr.Zero))
				count++;
		}

		// 4. Sparse file: 1 GiB logical, 0 allocated
		string sparsePath = Path.Combine(root, "sparse-1gib.bin");
		using (FileStream fs = File.Create(sparsePath))
		{
			uint returned;
			if (DeviceIoControl(fs.SafeFileHandle, FSCTL_SET_SPARSE, IntPtr.Zero, 0, IntPtr.Zero, 0, out returned, IntPtr.Zero))
			{
				fs.SetLength(1024L * 1024L * 1024L);
			}
		}
		count++;

		// 5. Duplicate files: 50 pairs of 16 KiB identical files + 50 unique files
		string dupRoot = Path.Combine(root, "duplicates");
		Directory.CreateDirectory(dupRoot);
		byte[] pairBuf = new byte[16 * 1024];
		for (int p = 0; p < 50; p++)
		{
			FillPattern(pairBuf, p * 31 + 1);
			File.WriteAllBytes(Path.Combine(dupRoot, "pair-" + p.ToString("D2") + "-a.bin"), pairBuf);
			File.WriteAllBytes(Path.Combine(dupRoot, "pair-" + p.ToString("D2") + "-b.bin"), pairBuf);
			count += 2;
		}
		for (int u = 0; u < 50; u++)
		{
			FillPattern(pairBuf, 10000 + u * 17);
			File.WriteAllBytes(Path.Combine(dupRoot, "uniq-" + u.ToString("D2") + ".bin"), pairBuf);
			count++;
		}

		return count;
	}

	private static void FillPattern(byte[] buffer, int seed)
	{
		unchecked
		{
			int x = seed;
			for (int i = 0; i < buffer.Length; i++)
			{
				x = (x * 1103515245) + 12345;
				buffer[i] = (byte)((x >> 16) & 0xFF);
			}
		}
	}

	private static void MeasureAnalysisDetailed(string root)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Stopwatch sw = Stopwatch.StartNew();
		Analysis report = Analysis.Run(root, CancellationToken.None, null, false, 100);
		sw.Stop();
		string notes = "Repeated=" + report.Repeated + ", Sparse=" + report.SparseCount;
		PrintRow("Analysis.Run (Detailed)", sw.ElapsedMilliseconds, report.Total.Files, notes);
	}

	private static void MeasureAnalysisFast(string root)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Stopwatch sw = Stopwatch.StartNew();
		Analysis report = Analysis.Run(root, CancellationToken.None, null, true, 100);
		sw.Stop();
		string notes = "Unknown=" + report.Total.Unknown;
		PrintRow("Analysis.Run (Fast)", sw.ElapsedMilliseconds, report.Total.Files, notes);
	}

	private static void MeasureScanWalk(string root, int fileCount)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Stopwatch sw = Stopwatch.StartNew();
		long last;
		using (MemoryStream ms = new MemoryStream())
		using (StreamWriter writer = new StreamWriter(ms))
		{
			Scan.output = writer;
			Scan.walk(root, 0, false, out last);
			writer.Flush();
			Scan.output = null;
		}
		sw.Stop();
		PrintRow("Scan.walk (TSV)", sw.ElapsedMilliseconds, fileCount, "Depth<=40");
	}

	private static void MeasureDuplicatesFind(string root)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Stopwatch sw = Stopwatch.StartNew();
		DuplicateReport report = Duplicates.Find(root, 1024, CancellationToken.None, null);
		sw.Stop();
		string notes = "Groups=" + report.Groups.Count + ", HardLinkOnly=" + report.HardLinkOnlyGroups;
		PrintRow("Duplicates.Find (SHA-256)", sw.ElapsedMilliseconds, report.FilesScanned, notes);
	}

	private static void PrintRow(string name, long ms, long files, string notes)
	{
		double seconds = ms / 1000.0;
		double filesPerSec = seconds > 0.0001 ? (files / seconds) : files;
		double peakMb = 0.0;
		using (Process proc = Process.GetCurrentProcess())
		{
			peakMb = proc.PeakWorkingSet64 / (1024.0 * 1024.0);
		}
		Console.WriteLine(string.Format(
			"| {0} | {1} | {2} | {3:N0} | {4:N2} | {5} |",
			name,
			ms,
			files,
			filesPerSec,
			peakMb,
			notes));
	}

	private static void SafeDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
				Directory.Delete(path, true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
