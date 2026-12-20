using System;
using System.Collections.Generic;
using System.IO;

internal enum ArtifactClass
{
    Unknown,
    Regenerable,
    PossiblyRegenerable,
    SharedCache,
    ApplicationManaged,
    ReviewRequired,
    Protected
}

internal sealed class ArtifactInfo
{
    public string Ecosystem;
    public string Kind;
    public ArtifactClass Classification;
    public bool AutoCleanupEligible;
    public bool RequiresInternetToRestore;
    public bool SharedAcrossProjects;
    public string WhyExists;
    public string GeneratedBy;
    public string RemovalImpact;
    public string OfficialCleanupCommand;
}

internal static class DevIntel
{
    private static readonly string[] ProtectedExtensions = new string[]
    {
        ".vhdx",
        ".vdi",
        ".vmdk",
        ".sqlite",
        ".sqlite3",
        ".db",
        ".mdf",
        ".ldf"
    };

	private static readonly string[] VirtualDiskExtensions = new string[]
	{
		".vhdx",
		".vdi",
		".vmdk"
	};

	private static readonly string[] DatabaseExtensions = new string[]
	{
		".sqlite",
		".sqlite3",
		".db",
		".mdf",
		".ldf"
	};

    private static readonly string[] DotNetProjectPatterns = new string[]
    {
        "*.csproj",
        "*.fsproj",
        "*.vbproj"
    };

    private static readonly string[] PythonBytecodeExtensions = new string[]
    {
        ".pyc",
        ".pyo"
    };

    internal static string FormatClass(ArtifactClass c)
    {
        switch (c)
        {
            case ArtifactClass.Regenerable:
                return "Regenerable";
            case ArtifactClass.PossiblyRegenerable:
                return "Possibly regenerable";
            case ArtifactClass.SharedCache:
                return "Shared cache";
            case ArtifactClass.ApplicationManaged:
                return "Application-managed";
            case ArtifactClass.ReviewRequired:
                return "Review required";
            case ArtifactClass.Protected:
                return "Protected";
            default:
                return "Unknown";
        }
    }

    internal static bool IsProtectedSystemOrDatabase(string fullPath)
    {
        if (string.IsNullOrEmpty(fullPath))
            return false;

        string normalized = fullPath.Replace('/', '\\');

        if (ContainsPathSegment(normalized, ".git") ||
            ContainsPathSegment(normalized, "WinSxS") ||
            ContainsPathSegment(normalized, "System32"))
        {
            return true;
        }

        if (HasExtension(normalized, ProtectedExtensions))
            return true;

        return false;
    }

    internal static ArtifactInfo Classify(string fullPath, string folderName, string parentPath)
    {
        if (string.IsNullOrEmpty(folderName) && !string.IsNullOrEmpty(fullPath))
            folderName = GetLastSegment(fullPath);

        if (string.IsNullOrEmpty(parentPath) && !string.IsNullOrEmpty(fullPath))
            parentPath = SafeGetDirectoryName(fullPath);

        string name = folderName == null ? string.Empty : folderName.Trim();
        string parentName = string.IsNullOrEmpty(parentPath) ? string.Empty : GetLastSegment(parentPath);
        string normalizedFull = string.IsNullOrEmpty(fullPath) ? string.Empty : fullPath.Replace('/', '\\');
        string normalizedParent = string.IsNullOrEmpty(parentPath) ? string.Empty : parentPath.Replace('/', '\\');

        // 1. Hard-protected system directories, git metadata, and database/disk files.
        if (IsProtectedSystemOrDatabase(fullPath))
        {
            return CreateProtected(
                "System / Data",
                GetProtectedKind(normalizedFull),
                "This location contains protected OS files, source-control history, or database/virtual-disk data.",
                "Windows OS, Git, database engine, or hypervisor",
                "Deleting it can break Windows, destroy commit history, or permanently corrupt databases/virtual disks.",
                string.Empty);
        }

		// 2. Containers & Virtualization (checked before generic VHDX check to provide accurate guidance).
		ArtifactInfo containerInfo = ClassifyContainersAndVirtualization(fullPath, name, normalizedFull);
		if (containerInfo != null)
			return containerInfo;

		// 3. Any folder directly holding virtual disk images or database files is protected before artifact matching.
		if (!string.IsNullOrEmpty(fullPath))
		{
			if (ContainsFileWithExtension(fullPath, VirtualDiskExtensions))
			{
				return CreateProtected(
					"Containers / WSL",
					"VirtualDisk",
					"This folder directly contains virtual disk image files (*.vhdx, *.vdi, or *.vmdk).",
					"WSL, Docker, Hyper-V, or a virtual machine manager",
					"Deleting virtual disk files permanently destroys container layers, Linux distributions, or VM state.",
					"Manage through the owning tool (for example: wsl --manage <Distro> --set-sparse true, or Hyper-V Manager).");
			}
			if (ContainsFileWithExtension(fullPath, DatabaseExtensions))
			{
				return CreateProtected(
					"System / Data",
					"Database",
					"This folder directly contains database files (*.sqlite, *.sqlite3, *.db, *.mdf, or *.ldf).",
					"Database engine or local application",
					"Deleting database files can permanently corrupt or destroy application and user data.",
					string.Empty);
			}
		}

		// 4. JavaScript / TypeScript
		ArtifactInfo jsInfo = ClassifyJavaScript(fullPath, name, parentPath, parentName, normalizedFull, normalizedParent);
		if (jsInfo != null)
			return jsInfo;

		// 5. Python
		ArtifactInfo pyInfo = ClassifyPython(fullPath, name, parentPath, parentName, normalizedFull, normalizedParent);
		if (pyInfo != null)
			return pyInfo;

		// 6. Rust
		ArtifactInfo rustInfo = ClassifyRust(fullPath, name, parentPath, parentName, normalizedFull);
		if (rustInfo != null)
			return rustInfo;

		// 7. Java / Android
		ArtifactInfo javaInfo = ClassifyJavaAndAndroid(fullPath, name, parentPath, parentName, normalizedFull);
		if (javaInfo != null)
			return javaInfo;

		// 8. .NET
		ArtifactInfo dotNetInfo = ClassifyDotNet(fullPath, name, parentPath, parentName, normalizedFull);
		if (dotNetInfo != null)
			return dotNetInfo;

		// 9. IDE / Editor
		ArtifactInfo ideInfo = ClassifyIde(fullPath, name, parentPath, parentName);
		if (ideInfo != null)
			return ideInfo;

		return CreateUnknown();
    }

    private static ArtifactInfo ClassifyContainersAndVirtualization(string fullPath, string name, string normalizedFull)
    {
        if (EqualsIgnoreCase(name, "DockerDesktopWSL") ||
            (EqualsIgnoreCase(name, "docker") &&
             (ContainsPathSegment(normalizedFull, "AppData") ||
              ContainsPathSegment(normalizedFull, "ProgramData") ||
              ContainsFileWithExtension(fullPath, new string[] { ".vhdx" }) ||
              SafeDirectoryExists(fullPath, "wsl") ||
              SafeDirectoryExists(fullPath, "data"))))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Containers / WSL",
                Kind = "Docker",
                Classification = ArtifactClass.ApplicationManaged,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = true,
                WhyExists = "Stores Docker Desktop images, container layers, build cache, or backing WSL virtual disks.",
                GeneratedBy = "Docker Desktop / Docker Engine",
                RemovalImpact = "Manual deletion corrupts Docker Desktop state and deletes containers, images, and volumes.",
                OfficialCleanupCommand = "Informational only: use Docker Desktop UI or run 'docker system prune' (review flags before running)."
            };
        }

        if (EqualsIgnoreCase(name, "wsl") &&
            (ContainsPathSegment(normalizedFull, "AppData") ||
             ContainsPathSegment(normalizedFull, "Packages") ||
             ContainsFileWithExtension(fullPath, new string[] { ".vhdx" }) ||
             SafeDirectoryExists(fullPath, "rootfs")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Containers / WSL",
                Kind = "WSL",
                Classification = ArtifactClass.ApplicationManaged,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = true,
                WhyExists = "Holds Windows Subsystem for Linux virtual disk files (such as ext4.vhdx) and distribution state.",
                GeneratedBy = "Windows Subsystem for Linux (WSL)",
                RemovalImpact = "Manual deletion destroys the Linux distribution filesystem, files, and installed packages.",
                OfficialCleanupCommand = "Informational only: inspect with 'wsl --list --verbose' or manage disk usage with 'wsl --manage <Distro>'."
            };
        }

        if (!string.IsNullOrEmpty(fullPath) &&
            ContainsFileWithExtension(fullPath, new string[] { ".vhdx" }) &&
            (normalizedFull.IndexOf("docker", StringComparison.OrdinalIgnoreCase) >= 0 ||
             normalizedFull.IndexOf("wsl", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            bool isDocker = normalizedFull.IndexOf("docker", StringComparison.OrdinalIgnoreCase) >= 0;
            return new ArtifactInfo
            {
                Ecosystem = "Containers / WSL",
                Kind = isDocker ? "Docker" : "WSL",
                Classification = ArtifactClass.Protected,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = true,
                WhyExists = "Contains a live virtual hard disk (*.vhdx) backing container or WSL Linux filesystems.",
                GeneratedBy = isDocker ? "Docker Desktop / WSL" : "Windows Subsystem for Linux (WSL)",
                RemovalImpact = "Deleting *.vhdx files directly causes permanent data loss and breaks registered distros or containers.",
                OfficialCleanupCommand = isDocker
                    ? "Informational only: use 'docker system prune' or compact via Docker Desktop / wsl --manage."
                    : "Informational only: manage via 'wsl --manage <Distro>' instead of deleting files directly."
            };
        }

        return null;
    }

    private static ArtifactInfo ClassifyJavaScript(
        string fullPath,
        string name,
        string parentPath,
        string parentName,
        string normalizedFull,
        string normalizedParent)
    {
        bool hasPackageJson = SafeFileExists(parentPath, "package.json");

        if (EqualsIgnoreCase(name, "node_modules") && hasPackageJson)
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Node",
                Classification = ArtifactClass.Regenerable,
                AutoCleanupEligible = true,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = false,
                WhyExists = "Installed third-party JavaScript/TypeScript packages declared in package.json.",
                GeneratedBy = "npm, yarn, pnpm, or bun",
                RemovalImpact = "Project cannot run or build until packages are reinstalled (requires internet or local cache).",
                OfficialCleanupCommand = "npm ci (or npm install / pnpm install / yarn install)"
            };
        }

        if (EqualsIgnoreCase(name, ".next") && hasPackageJson)
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Next.js",
                Classification = ArtifactClass.Regenerable,
                AutoCleanupEligible = true,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Compiled Next.js build output, server bundles, and incremental cache.",
                GeneratedBy = "Next.js (next dev / next build)",
                RemovalImpact = "Next build or dev server start will take longer while regenerating this folder.",
                OfficialCleanupCommand = "next build (regenerates automatically)"
            };
        }

        if (EqualsIgnoreCase(name, ".nuxt") && hasPackageJson)
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Nuxt",
                Classification = ArtifactClass.Regenerable,
				AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Generated Nuxt runtime artifacts, types, and dev/build cache.",
                GeneratedBy = "Nuxt (nuxi dev / nuxi build)",
                RemovalImpact = "Next Nuxt command will regenerate types and build artifacts.",
                OfficialCleanupCommand = "nuxi prepare (or nuxi build)"
            };
        }

        if (EqualsIgnoreCase(name, ".turbo") && (hasPackageJson || SafeFileExists(parentPath, "turbo.json")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Turbo",
                Classification = ArtifactClass.Regenerable,
				AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Local Turborepo task output cache for speeding up monorepo builds.",
                GeneratedBy = "Turborepo (turbo)",
                RemovalImpact = "Future monorepo tasks will run cold until the local cache warms up again.",
                OfficialCleanupCommand = "turbo run build --force (regenerates cache)"
            };
        }

        if (EqualsIgnoreCase(name, ".vite") && hasPackageJson)
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Vite",
                Classification = ArtifactClass.Regenerable,
				AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Pre-bundled dependency cache created by Vite to speed up local development.",
                GeneratedBy = "Vite",
                RemovalImpact = "Next dev server start will re-optimize dependencies briefly.",
                OfficialCleanupCommand = "vite --force (regenerates cache)"
            };
        }

        // Check Gradle before JS/TS for "build" so Android/Java repos with a package.json stay accurate.
        if (EqualsIgnoreCase(name, "build") &&
            (SafeFileExists(parentPath, "build.gradle") || SafeFileExists(parentPath, "build.gradle.kts")))
        {
            return null;
        }

        if ((EqualsIgnoreCase(name, "dist") || EqualsIgnoreCase(name, "build")) && hasPackageJson)
        {
            return new ArtifactInfo
            {
                Ecosystem = "JavaScript / TypeScript",
                Kind = "Node",
                Classification = ArtifactClass.PossiblyRegenerable,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Likely compiled production bundle or build output for a Node/web project.",
                GeneratedBy = "Project build script in package.json (e.g. tsc, Vite, Webpack, Rollup)",
                RemovalImpact = "Verify no hand-edited or release-only artifacts live here before deleting; must be rebuilt to deploy.",
                OfficialCleanupCommand = "npm run build (review package.json scripts first)"
            };
        }

        if (EqualsIgnoreCase(name, "_cacache") &&
            (EqualsIgnoreCase(parentName, "npm-cache") ||
             SafeDirectoryExists(fullPath, "content-v2") ||
             SafeDirectoryExists(fullPath, "index-v5")))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Shared content-addressable package cache used by npm across projects.",
                "npm",
                "Packages must be re-downloaded on future installs when offline or after cache removal.",
                "npm cache clean --force");
        }

        if (EqualsIgnoreCase(name, "npm-cache") &&
            (SafeDirectoryExists(fullPath, "_cacache") ||
             SafeDirectoryExists(fullPath, "_npx") ||
             ContainsPathSegment(normalizedFull, "AppData")))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Shared npm download and npx execution cache across multiple projects.",
                "npm",
                "Clearing it forces npm to re-download packages on future installs.",
                "npm cache clean --force");
        }

        if (EqualsIgnoreCase(name, "cache") && EqualsIgnoreCase(parentName, "yarn"))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Shared Yarn package cache used across projects on this machine.",
                "Yarn",
                "Future Yarn installs will re-download cached packages.",
                "yarn cache clean");
        }

        if (EqualsIgnoreCase(name, "yarn") && SafeDirectoryExists(fullPath, "cache"))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Shared Yarn data and package cache directory.",
                "Yarn",
                "Future Yarn installs will re-download cached packages.",
                "yarn cache clean");
        }

        if (EqualsIgnoreCase(name, ".pnpm-store") &&
            (SafeDirectoryExists(fullPath, "v3") ||
             SafeDirectoryExists(fullPath, "v10") ||
             SafeDirectoryExists(fullPath, "files") ||
             ContainsPathSegment(normalizedFull, "AppData")))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Global content-addressable pnpm package store hard-linked into projects.",
                "pnpm",
                "Removing it breaks pnpm's shared cache and forces re-downloading packages for all projects.",
                "pnpm store prune");
        }

        if (EqualsIgnoreCase(name, "pnpm") &&
            (SafeDirectoryExists(fullPath, "store") ||
             ContainsPathSegment(normalizedFull, "AppData") ||
             ContainsPathSegment(normalizedParent, "cache")))
        {
            return CreateSharedCache(
                "JavaScript / TypeScript",
                "Cache",
                "Shared pnpm store and cache directory used across projects.",
                "pnpm",
                "Removing it forces pnpm to re-download packages across projects.",
                "pnpm store prune");
        }

        return null;
    }

    private static ArtifactInfo ClassifyPython(
        string fullPath,
        string name,
        string parentPath,
        string parentName,
        string normalizedFull,
        string normalizedParent)
    {
        if (EqualsIgnoreCase(name, "__pycache__") &&
            (ContainsFileWithExtension(fullPath, PythonBytecodeExtensions) ||
             ContainsFileWithExtension(parentPath, new string[] { ".py" })))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Python",
                Kind = "Python",
                Classification = ArtifactClass.Regenerable,
				AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Compiled Python bytecode (*.pyc) cached to speed up module imports.",
                GeneratedBy = "CPython interpreter",
                RemovalImpact = "Python will recompile modules automatically on the next import.",
                OfficialCleanupCommand = "Generated automatically on next Python run"
            };
        }

        if (EqualsIgnoreCase(name, ".pytest_cache") &&
            (SafeFileExists(fullPath, "CACHEDIR.TAG") ||
             SafeDirectoryExists(fullPath, "v") ||
             SafeFileExists(parentPath, "pyproject.toml") ||
             SafeFileExists(parentPath, "pytest.ini") ||
             SafeFileExists(parentPath, "setup.cfg") ||
             SafeFileExists(parentPath, "tox.ini")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Python",
                Kind = "Python",
                Classification = ArtifactClass.Regenerable,
				AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Stores pytest last-failed and stepwise test state between test runs.",
                GeneratedBy = "pytest",
                RemovalImpact = "Loses --lf / --ff test history; recreated on the next pytest run.",
                OfficialCleanupCommand = "pytest --cache-clear"
            };
        }

        if ((EqualsIgnoreCase(name, ".venv") || EqualsIgnoreCase(name, "venv")) &&
            SafeFileExists(fullPath, "pyvenv.cfg"))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Python",
                Kind = "Python",
                Classification = ArtifactClass.PossiblyRegenerable,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = false,
                WhyExists = "Project-local Python virtual environment verified by pyvenv.cfg.",
                GeneratedBy = "python -m venv, virtualenv, uv, or Poetry",
                RemovalImpact = "Must be recreated and packages reinstalled; may contain unpinned or local editable installs.",
                OfficialCleanupCommand = "python -m venv .venv && pip install -r requirements.txt"
            };
        }

        if ((EqualsIgnoreCase(name, "pip") &&
             (SafeDirectoryExists(fullPath, "cache") ||
              SafeDirectoryExists(fullPath, "http") ||
              SafeDirectoryExists(fullPath, "http-v2") ||
              SafeDirectoryExists(fullPath, "wheels") ||
              ContainsPathSegment(normalizedFull, "AppData") ||
              ContainsPathSegment(normalizedFull, ".cache"))) ||
            ((EqualsIgnoreCase(name, "cache") ||
              EqualsIgnoreCase(name, "http") ||
              EqualsIgnoreCase(name, "http-v2") ||
              EqualsIgnoreCase(name, "wheels")) &&
             ContainsPathSegment(normalizedParent, "pip")))
        {
            return CreateSharedCache(
                "Python",
                "Cache",
                "Shared pip wheel and HTTP download cache across Python environments.",
                "pip",
                "Future pip installs will re-download wheels and source distributions.",
                "pip cache purge");
        }

        if ((EqualsIgnoreCase(name, "pypoetry") &&
             (SafeDirectoryExists(fullPath, "cache") ||
              ContainsPathSegment(normalizedFull, "AppData") ||
              ContainsPathSegment(normalizedFull, ".cache"))) ||
            (EqualsIgnoreCase(name, "cache") && EqualsIgnoreCase(parentName, "pypoetry")))
        {
            return CreateSharedCache(
                "Python",
                "Cache",
                "Shared Poetry cache storing downloaded packages and metadata.",
                "Poetry",
                "Future Poetry installs will re-download packages and rebuild wheels.",
                "poetry cache clear --all .");
        }

        if ((EqualsIgnoreCase(name, "pkgs") &&
             (normalizedParent.IndexOf("conda", StringComparison.OrdinalIgnoreCase) >= 0 ||
              normalizedParent.IndexOf("mamba", StringComparison.OrdinalIgnoreCase) >= 0 ||
              normalizedParent.IndexOf("miniforge", StringComparison.OrdinalIgnoreCase) >= 0)) ||
            (EqualsIgnoreCase(name, "conda") && SafeDirectoryExists(fullPath, "pkgs")))
        {
            return CreateSharedCache(
                "Python",
                "Cache",
                "Shared Conda package cache used to populate environments across projects.",
                "Conda / Mamba",
                "Removing unused tarballs is safe via conda clean, but deleting the whole folder can affect hard-linked environments.",
                "conda clean --all");
        }

        return null;
    }

    private static ArtifactInfo ClassifyRust(
        string fullPath,
        string name,
        string parentPath,
        string parentName,
        string normalizedFull)
    {
        if (EqualsIgnoreCase(name, "target") && SafeFileExists(parentPath, "Cargo.toml"))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Rust",
                Kind = "Rust",
                Classification = ArtifactClass.Regenerable,
                AutoCleanupEligible = true,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Compiled Rust binaries, intermediate crates, and incremental build artifacts.",
                GeneratedBy = "Cargo (cargo build / cargo check / cargo test)",
                RemovalImpact = "The next Cargo build will recompile dependencies from scratch, taking extra CPU time.",
                OfficialCleanupCommand = "cargo clean"
            };
        }

        if (((EqualsIgnoreCase(name, "registry") || EqualsIgnoreCase(name, "git")) &&
             (EqualsIgnoreCase(parentName, ".cargo") || ContainsPathSegment(normalizedFull, ".cargo"))) ||
            (EqualsIgnoreCase(name, ".cargo") &&
             (SafeDirectoryExists(fullPath, "registry") || SafeDirectoryExists(fullPath, "git"))))
        {
            return CreateSharedCache(
                "Rust",
                "Cache",
                "Shared Cargo crate index, downloaded sources, and git dependency cache.",
                "Cargo",
                "Clearing it forces Cargo to re-download crates from crates.io or git on the next build.",
                "Informational only: review .cargo/registry/cache before removing unused crate archives.");
        }

        return null;
    }

    private static ArtifactInfo ClassifyJavaAndAndroid(
        string fullPath,
        string name,
        string parentPath,
        string parentName,
        string normalizedFull)
    {
        if (EqualsIgnoreCase(name, "build") &&
            (SafeFileExists(parentPath, "build.gradle") || SafeFileExists(parentPath, "build.gradle.kts")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Java / Android",
                Kind = "Gradle",
                Classification = ArtifactClass.PossiblyRegenerable,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Compiled classes, APKs/AABs, and intermediate build outputs for a Gradle project.",
                GeneratedBy = "Gradle",
                RemovalImpact = "Project must be rebuilt; verify no exported release artifacts are stored only here.",
                OfficialCleanupCommand = "gradlew clean"
            };
        }

        if ((EqualsIgnoreCase(name, "caches") &&
             (EqualsIgnoreCase(parentName, ".gradle") || ContainsPathSegment(normalizedFull, ".gradle"))) ||
            (EqualsIgnoreCase(name, ".gradle") &&
             (SafeDirectoryExists(fullPath, "caches") || SafeDirectoryExists(fullPath, "wrapper"))))
        {
            return CreateSharedCache(
                "Java / Android",
                "Gradle",
                "Shared Gradle dependency cache, build cache, and wrapper distributions.",
                "Gradle",
                "Clearing it forces Gradle to re-download dependencies and Gradle distributions on future builds.",
                "Informational only: stop Gradle daemons first (gradlew --stop) before cleaning caches.");
        }

        if ((EqualsIgnoreCase(name, "repository") && EqualsIgnoreCase(parentName, ".m2")) ||
            (EqualsIgnoreCase(name, ".m2") && SafeDirectoryExists(fullPath, "repository")))
        {
            return CreateSharedCache(
                "Java / Android",
                "Maven",
                "Local Maven repository cache shared across Java projects.",
                "Maven",
                "Clearing it forces Maven to re-download artifacts (and may lose locally installed snapshots).",
                "Informational only: use 'mvn dependency:purge-local-repository' per project when appropriate.");
        }

        if ((EqualsIgnoreCase(name, "avd") &&
             (EqualsIgnoreCase(parentName, ".android") || ContainsPathSegment(normalizedFull, ".android"))) ||
            (EqualsIgnoreCase(name, ".android") && SafeDirectoryExists(fullPath, "avd")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "Java / Android",
                Kind = "Android",
                Classification = ArtifactClass.ApplicationManaged,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = true,
                SharedAcrossProjects = true,
                WhyExists = "Stores Android Virtual Device (emulator) images, snapshots, and user data.",
                GeneratedBy = "Android Studio / Android Emulator",
                RemovalImpact = "Deleting AVD files removes configured emulators, installed test apps, and emulator data.",
                OfficialCleanupCommand = "Informational only: manage emulators via Android Studio Device Manager or avdmanager."
            };
        }

        return null;
    }

    private static ArtifactInfo ClassifyDotNet(
        string fullPath,
        string name,
        string parentPath,
        string parentName,
        string normalizedFull)
    {
        bool hasDotNetProject = HasAnyMatchingFile(parentPath, DotNetProjectPatterns);

        if (EqualsIgnoreCase(name, "obj") && hasDotNetProject)
        {
            return new ArtifactInfo
            {
                Ecosystem = ".NET",
                Kind = "DotNet",
                Classification = ArtifactClass.Regenerable,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Intermediate MSBuild compilation output and NuGet restore assets for a .NET project.",
                GeneratedBy = "dotnet build / MSBuild",
                RemovalImpact = "Requires restore and rebuild before compiling again. Kept non-auto-eligible for safety.",
                OfficialCleanupCommand = "dotnet clean"
            };
        }

        if (EqualsIgnoreCase(name, "bin") && hasDotNetProject)
        {
            return new ArtifactInfo
            {
                Ecosystem = ".NET",
                Kind = "DotNet",
                Classification = ArtifactClass.PossiblyRegenerable,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Compiled .NET assemblies, executables, and copied runtime dependencies.",
                GeneratedBy = "dotnet build / MSBuild",
                RemovalImpact = "Verify no local data or config files are stored alongside compiled binaries before deleting.",
                OfficialCleanupCommand = "dotnet clean"
            };
        }

        if ((EqualsIgnoreCase(name, "packages") &&
             (EqualsIgnoreCase(parentName, ".nuget") || ContainsPathSegment(normalizedFull, ".nuget"))) ||
            (EqualsIgnoreCase(name, ".nuget") && SafeDirectoryExists(fullPath, "packages")))
        {
            return CreateSharedCache(
                ".NET",
                "DotNet",
                "Global NuGet packages cache shared across .NET solutions on this machine.",
                "NuGet / dotnet CLI",
                "Clearing it forces NuGet to re-download packages on the next restore.",
                "dotnet nuget locals all --clear");
        }

        return null;
    }

    private static ArtifactInfo ClassifyIde(string fullPath, string name, string parentPath, string parentName)
    {
        if (EqualsIgnoreCase(name, ".vs") &&
            (HasAnyMatchingFile(parentPath, new string[] { "*.sln", "*.csproj", "*.fsproj", "*.vbproj" }) ||
             SafeFileExists(parentPath, "CMakeLists.txt") ||
             SafeFileExists(fullPath, "ProjectSettings.json") ||
             SafeDirectoryExists(fullPath, "v17") ||
             SafeDirectoryExists(fullPath, "v16") ||
             SafeDirectoryExists(fullPath, "v15")))
        {
            return new ArtifactInfo
            {
                Ecosystem = "IDE / Editor",
                Kind = "IDE",
                Classification = ArtifactClass.ReviewRequired,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "Visual Studio local workspace index, IntelliSense cache, and user-specific solution state.",
                GeneratedBy = "Visual Studio",
                RemovalImpact = "Close Visual Studio first. Deleting resets breakpoints/open tabs and rebuilds IntelliSense indexes.",
                OfficialCleanupCommand = "Informational only: close Visual Studio before reviewing or removing .vs."
            };
        }

        if (EqualsIgnoreCase(name, ".idea") &&
            (SafeFileExists(fullPath, "workspace.xml") ||
             SafeFileExists(fullPath, "modules.xml") ||
             SafeFileExists(fullPath, "misc.xml") ||
             HasAnyMatchingFile(fullPath, new string[] { "*.iml" })))
        {
            return new ArtifactInfo
            {
                Ecosystem = "IDE / Editor",
                Kind = "IDE",
                Classification = ArtifactClass.ReviewRequired,
                AutoCleanupEligible = false,
                RequiresInternetToRestore = false,
                SharedAcrossProjects = false,
                WhyExists = "JetBrains IDE project configuration, run configurations, and local workspace state.",
                GeneratedBy = "JetBrains IDEs (IntelliJ IDEA, Rider, WebStorm, PyCharm, etc.)",
                RemovalImpact = "May delete custom run configurations, code style settings, or SDK mappings.",
                OfficialCleanupCommand = "Informational only: review run configurations and version-controlled files before deleting."
            };
        }

        if ((EqualsIgnoreCase(name, "Cache") || EqualsIgnoreCase(name, "CachedData")) &&
            EqualsIgnoreCase(parentName, "Code"))
        {
            return CreateSharedCache(
                "IDE / Editor",
                "IDE",
                "Cached bytecode and renderer data created by Visual Studio Code.",
                "Visual Studio Code",
                "Safe to regenerate after closing VS Code; startup may be slightly slower once.",
                "Informational only: close VS Code before clearing Cache or CachedData.");
        }

        return null;
    }

    private static ArtifactInfo CreateSharedCache(
        string ecosystem,
        string kind,
        string whyExists,
        string generatedBy,
        string removalImpact,
        string officialCleanupCommand)
    {
        return new ArtifactInfo
        {
            Ecosystem = ecosystem,
            Kind = kind,
            Classification = ArtifactClass.SharedCache,
            AutoCleanupEligible = false,
            RequiresInternetToRestore = true,
            SharedAcrossProjects = true,
            WhyExists = whyExists,
            GeneratedBy = generatedBy,
            RemovalImpact = removalImpact,
            OfficialCleanupCommand = officialCleanupCommand
        };
    }

    private static ArtifactInfo CreateProtected(
        string ecosystem,
        string kind,
        string whyExists,
        string generatedBy,
        string removalImpact,
        string officialCleanupCommand)
    {
        return new ArtifactInfo
        {
            Ecosystem = ecosystem,
            Kind = kind,
            Classification = ArtifactClass.Protected,
            AutoCleanupEligible = false,
            RequiresInternetToRestore = false,
            SharedAcrossProjects = false,
            WhyExists = whyExists,
            GeneratedBy = generatedBy,
            RemovalImpact = removalImpact,
            OfficialCleanupCommand = officialCleanupCommand
        };
    }

    private static ArtifactInfo CreateUnknown()
    {
        return new ArtifactInfo
        {
            Ecosystem = "Unknown",
            Kind = "Unknown",
            Classification = ArtifactClass.Unknown,
            AutoCleanupEligible = false,
            RequiresInternetToRestore = false,
            SharedAcrossProjects = false,
            WhyExists = "No verified developer artifact manifest or structural signature was matched.",
            GeneratedBy = "Unknown",
            RemovalImpact = "Unknown — do not remove without manual inspection.",
            OfficialCleanupCommand = string.Empty
        };
    }

    private static string GetProtectedKind(string normalizedFull)
    {
        if (ContainsPathSegment(normalizedFull, ".git"))
            return "Git";
        if (ContainsPathSegment(normalizedFull, "WinSxS") || ContainsPathSegment(normalizedFull, "System32"))
            return "Windows";
        if (HasExtension(normalizedFull, VirtualDiskExtensions))
            return "VirtualDisk";
        return "Database";
    }

    private static bool EqualsIgnoreCase(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsPathSegment(string normalizedPath, string segment)
    {
        if (string.IsNullOrEmpty(normalizedPath) || string.IsNullOrEmpty(segment))
            return false;

        string[] parts = normalizedPath.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            if (EqualsIgnoreCase(parts[i], segment))
                return true;
        }
        return false;
    }

    private static bool HasExtension(string path, string[] extensions)
    {
        if (string.IsNullOrEmpty(path) || extensions == null)
            return false;

        string ext;
        try
        {
            ext = Path.GetExtension(path);
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (string.IsNullOrEmpty(ext))
            return false;

        for (int i = 0; i < extensions.Length; i++)
        {
            if (EqualsIgnoreCase(ext, extensions[i]))
                return true;
        }
        return false;
    }

    private static string GetLastSegment(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        string trimmed = path.TrimEnd('\\', '/');
        int idx = trimmed.LastIndexOfAny(new char[] { '\\', '/' });
        if (idx < 0)
            return trimmed;
        return trimmed.Substring(idx + 1);
    }

    private static string SafeGetDirectoryName(string path)
    {
        if (string.IsNullOrEmpty(path))
            return string.Empty;

        try
        {
            string trimmed = path.TrimEnd('\\', '/');
            string parent = Path.GetDirectoryName(trimmed);
            return parent == null ? string.Empty : parent;
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
        catch (PathTooLongException)
        {
            return string.Empty;
        }
    }

    private static bool SafeFileExists(string directory, string fileName)
    {
        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName))
            return false;

        try
        {
            return File.Exists(Path.Combine(directory, fileName));
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static bool SafeDirectoryExists(string directory, string childName)
    {
        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(childName))
            return false;

        try
        {
            return Directory.Exists(Path.Combine(directory, childName));
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static bool HasAnyMatchingFile(string directory, string[] patterns)
    {
        if (string.IsNullOrEmpty(directory) || patterns == null)
            return false;

        try
        {
            if (!Directory.Exists(directory))
                return false;

            for (int i = 0; i < patterns.Length; i++)
            {
                using (IEnumerator<string> en = Directory.EnumerateFiles(directory, patterns[i], SearchOption.TopDirectoryOnly).GetEnumerator())
                {
                    if (en.MoveNext())
                        return true;
                }
            }
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }

        return false;
    }

    private static bool ContainsFileWithExtension(string directory, string[] extensions)
    {
        if (string.IsNullOrEmpty(directory) || extensions == null)
            return false;

        try
        {
            if (!Directory.Exists(directory))
                return false;

            foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
            {
                if (HasExtension(file, extensions))
                    return true;
            }
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }

        return false;
    }
}
