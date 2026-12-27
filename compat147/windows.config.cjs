const base = require("../electron-builder.config.js");
const { signtoolOptions, ...win } = base.win;
module.exports = {
    ...base,
    productName: "BSManager rus364",
    appId: "io.github.rus364.bsmanager",
    electronVersion: require("../package-lock.json").packages["node_modules/electron"].version,
    npmRebuild: false,
    publish: null,
    fileAssociations: [],
    win: { ...win, target: ["nsis"] },
    extraResources: [...base.extraResources, { from: "LICENSE", to: "BSManager-LICENSE.txt" }],
    nsis: { oneClick: false, perMachine: false, allowToChangeInstallationDirectory: true,
        artifactName: "BSManager-rus364-1.47.0-x64.exe" }
};
