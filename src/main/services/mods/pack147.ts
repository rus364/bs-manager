import path from "path";
import { createHash } from "crypto";
import { promises as fs } from "fs";
import { BsmZipExtractor } from "../../models/bsm-zip-extractor.class";

const digest = "fd7a30b0738197e8ac41bf0e95d9545ef15d1ecd7aa6767864630281ccb5e4d8";
const dependencies = [
    "Plugins/BSML.dll", "Plugins/SiraUtil.dll", "Plugins/SongCore.dll", "Plugins/CustomJSONData.dll",
    "Plugins/AssetBundleLoadingTools.dll", "Plugins/BS_Utils.dll", "Plugins/CameraUtils.dll",
    "Libs/BeatSaberPlaylistsLib.dll", "Libs/BeatSaverSharp.dll", "Libs/SongDetailsCache.dll",
    "Libs/Unity.XR.Hands.dll", "Libs/OpenVR.dll", "Libs/protobuf-net.dll", "Libs/0Harmony.dll"
];

async function exists(file: string): Promise<boolean> {
    try { await fs.lstat(file); return true; }
    catch (error) {
        if ((error as NodeJS.ErrnoException).code === "ENOENT") return false;
        throw error;
    }
}

export async function queuePack(root: string, version: string, archive: string): Promise<string[]> {
    if (version !== "1.47.0") throw new Error("Requires Beat Saber 1.47.0");
    const data = await fs.readFile(archive);
    if (createHash("sha256").update(data).digest("hex") !== digest) throw new Error("BS147-Mods.zip SHA-256 mismatch");
    const pending = path.join(root, "IPA", "Pending");
    const target = path.join(pending, "Plugins");
    for (const dir of [path.join(root, "IPA"), pending, target, path.join(root, "Plugins")]) {
        if (await exists(dir) && !(await fs.lstat(dir)).isDirectory()) throw new Error("Linked or invalid folder: " + dir);
    }
    const missing: string[] = [];
    for (const file of dependencies) {
        if (!await exists(path.join(root, file)) && !await exists(path.join(pending, file))) missing.push(file);
    }
    if (missing.length) throw new Error("Missing dependencies / Не хватает зависимостей\n" + missing.join("\n"));
    const zip = await BsmZipExtractor.fromBuffer(data);
    const added: string[] = [];
    try {
        const entries = await zip.filterEntries(() => true);
        if (entries.length !== 19 || entries.some(e => !/^Plugins\/[A-Za-z0-9_]+\.dll$/.test(e.fileName))) throw new Error("Invalid layout");
        const files = entries.map(e => e.fileName);
        await fs.mkdir(target, {recursive:true});
        const changes: string[] = [];
        for (const entry of entries) {
            const dest = path.join(pending, entry.fileName);
            if (await exists(dest)) {
                if (!(await fs.lstat(dest)).isFile() || !(await fs.readFile(dest)).equals(await entry.read()))
                    throw new Error("Pending conflict / Уже ожидает установки: " + entry.fileName);
            } else changes.push(entry.fileName);
        }
        if (!changes.length) return files;
        const backup = await fs.mkdtemp(path.join(root, "BS147-backup-"));
        for (const file of changes) {
            const active = path.join(root, file);
            if (await exists(active)) {
                if (!(await fs.lstat(active)).isFile()) throw new Error("Invalid file: " + file);
                await fs.copyFile(active, path.join(backup, path.basename(file)));
            }
        }
        for (const entry of entries) {
            if (!changes.includes(entry.fileName)) continue;
            const dest = path.join(pending, entry.fileName);
            const handle = await fs.open(dest, "wx");
            added.push(dest);
            try { await handle.writeFile(await entry.read()); } finally { await handle.close(); }
        }
        return files;
    } catch (error) {
        await Promise.allSettled(added.map(file => fs.unlink(file)));
        throw error;
    } finally { zip.close(); }
}
