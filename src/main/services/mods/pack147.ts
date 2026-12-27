import { dialog } from "electron";

const installPack = require("./rus364/desktop.cjs");
// Webpack targets the Electron main process. Expose only the built-ins used by this installer.
const modules = new Map<string, unknown>([
    ["node:fs", require("fs")],
    ["node:path", require("path")],
    ["node:os", require("os")],
    ["node:crypto", require("crypto")],
    ["node:util", require("util")],
    ["node:child_process", require("child_process")],
    ["node:zlib", require("zlib")],
]);
export function queuePack(root: string, version: string, progress: (n: number, total: number, label: string) => void): Promise<string[]> {
    return installPack(root, version, progress, (name: string) => modules.get(name), dialog);
}
