-- 功能7: 一键清理重复图片
-- 基于 MD5 检测内容重复的图片(物理文件不同但内容相同), 一键自动合并:
-- 保留优先级: 九宫格 > 引用最多 > 已导出 > 最早创建;
-- 同包组: 组内按上述优先级保留条目, 其余改写引用后删除;
-- 跨包组: 图片收拢到 Common 包 /Res/ 并设置导出, 各包引用统一改指 Common;
--         收拢目标本身未设九宫格而待删副本有时, 先把九宫格设置迁到目标再删除。
-- 与功能6(一键合并同文件重复ID)互补: 功能6处理不同ID指向同一物理文件,
-- 本功能处理MD5相同但物理文件不同的重复。

---@type CS.FairyEditor.App
local App = App
local utils = require("utils")

local M = {}

-- 收拢目标公共包名与资源路径
local COMMON_PKG_NAME = "Common"
local COMMON_RES_PATH = "/Res/"

--- 扫描全部包, 构建 MD5 → 条目列表 映射
---@return table hashMap
local function buildMD5HashMap()
    local md5Provider = CS.System.Security.Cryptography.MD5.Create()
    local hashMap = {}
    for _, pkg in ipairs(utils.getAllPackages()) do
        local items = pkg.items
        for i = 0, items.Count - 1 do
            local item = items[i]
            if item.type == "image" and not utils.isExcludedPath(item.path) then
                local filePath = utils.getImageFilePath(pkg, item)
                if CS.System.IO.File.Exists(filePath) then
                    local ok, hash = pcall(function()
                        local bytes = CS.System.IO.File.ReadAllBytes(filePath)
                        local hashBytes = md5Provider:ComputeHash(bytes)
                        return CS.System.BitConverter.ToString(hashBytes):gsub("-", "")
                    end)
                    if ok and hash then
                        if not hashMap[hash] then hashMap[hash] = {} end
                        hashMap[hash][#hashMap[hash] + 1] = { pkg = pkg, item = item, filePath = filePath }
                    end
                end
            end
        end
    end
    md5Provider:Dispose()
    return hashMap
end

--- 将条目的引用改写到目标条目并删除该条目
---@param e table {pkg, item, filePath}
---@param targetItem FPackageItem
---@param stats table 汇总统计
---@return boolean 是否成功
local function replaceAndDelete(e, targetItem, stats)
    local ok, result = pcall(function()
        local query = CS.FairyEditor.DependencyQuery()
        query:QueryReferences(App.project, e.item:GetURL())
        local refCount = query.references and query.references.Count or 0
        if refCount > 0 then
            query:ReplaceReferences(targetItem)
            stats.rewrittenRefs = stats.rewrittenRefs + refCount
        end
        -- 快照写回删除: 防止组内混有同文件多ID时误删共享物理文件
        return utils.deleteItemKeepFile(e.item, e.filePath)
    end)
    if not ok then
        fprint("[AtlasOrganizer] 合并条目失败: " .. tostring(result))
        return false
    end
    if result then
        stats.deletedItems = stats.deletedItems + 1
        stats.touchedPkgs[e.pkg] = true
        return true
    end
    return false
end

--- 目标条目缺少九宫格时, 把待删除副本的九宫格设置迁到目标(内容相同的图片网格坐标可直接复用)
---@param group table {entries}
---@param target table {pkg, item, nineSlice}
---@param stats table
---@return boolean 是否可继续删除副本(false 表示迁移失败)
local function ensureNineSliceOnTarget(group, target, stats)
    if target.nineSlice then return true end

    local src = nil
    for _, e in ipairs(group.entries) do
        if e.item ~= target.item and e.nineSlice and (not src or utils.isBetterKeep(e, src)) then
            src = e
        end
    end
    if not src then return true end

    local ok, err = utils.copyNineSliceSettings(src.item, target.item)
    if not ok then
        fprint(string.format("[AtlasOrganizer] [跳过] 九宫格迁移失败: [%s]%s → [%s]%s - %s",
            src.pkg.name, src.item.fileName, target.pkg.name, target.item.fileName, tostring(err)))
        return false
    end

    target.nineSlice = true
    stats.migratedNineSlice = stats.migratedNineSlice + 1
    fprint(string.format("[AtlasOrganizer] 九宫格迁移: [%s]%s → [%s]%s",
        src.pkg.name, src.item.fileName, target.pkg.name, target.item.fileName))
    return true
end

--- 同包组: 组内保留最优条目, 其余改写引用后删除
---@param group table {entries}
---@param stats table
local function cleanSamePackageGroup(group, stats)
    local entries = group.entries
    local keep = entries[1]
    for i = 2, #entries do
        if utils.isBetterKeep(entries[i], keep) then keep = entries[i] end
    end

    local details = {}
    for _, e in ipairs(entries) do
        if e.item ~= keep.item then
            if replaceAndDelete(e, keep.item, stats) then
                details[#details + 1] = string.format("%s→%s", e.item.id, keep.item.id)
            else
                details[#details + 1] = string.format("%s→失败", e.item.id)
            end
        end
    end

    stats.mergedGroups = stats.mergedGroups + 1
    fprint(string.format("[AtlasOrganizer] [%s] %s 保留 %s%s，合并: %s",
        keep.pkg.name, keep.item.fileName, keep.item.id,
        keep.nineSlice and "（九宫格）" or "", table.concat(details, "、")))
end

--- 跨包组: 收拢到 Common 包 /Res/ 并设置导出
---@param group table {entries}
---@param commonPkg FPackage|nil
---@param stats table
local function cleanCrossPackageGroup(group, commonPkg, stats)
    local entries = group.entries

    if not commonPkg then
        stats.skippedGroups = stats.skippedGroups + 1
        local locations = {}
        for _, e in ipairs(entries) do
            locations[#locations + 1] = e.pkg.name .. ":" .. e.item.fileName
        end
        fprint("[AtlasOrganizer] [跳过] 未找到 Common 包，无法收拢: " .. table.concat(locations, " || "))
        return
    end

    -- 收拢目标: 组内已有 Common 条目则取其中最优者(B1), 否则从源文件导入新条目(B2)
    local target = nil
    for _, e in ipairs(entries) do
        if e.pkg.name == COMMON_PKG_NAME and (not target or utils.isBetterKeep(e, target)) then
            target = e
        end
    end

    if target then
        -- B1: 归位到 /Res/ 并设为导出(MoveItem 改 path 不改 id, 既有引用自动跟随)
        local ok, err = pcall(function()
            if target.item.path ~= COMMON_RES_PATH then
                commonPkg:EnsurePathExists(COMMON_RES_PATH, true)
                commonPkg:MoveItem(target.item, COMMON_RES_PATH)
                stats.movedItems = stats.movedItems + 1
            end
            if not target.item.exported then
                target.item.exported = true
                stats.exportedItems = stats.exportedItems + 1
            end
            stats.touchedPkgs[commonPkg] = true
        end)
        if not ok then
            stats.skippedGroups = stats.skippedGroups + 1
            fprint("[AtlasOrganizer] [跳过] Common 条目归位失败: " .. tostring(err))
            return
        end
    else
        -- B2: 从最优条目导入 Common
        local src = entries[1]
        for i = 2, #entries do
            if utils.isBetterKeep(entries[i], src) then src = entries[i] end
        end

        -- 源文件无扩展名时 ImportResource 按源文件后缀判定类型, 会建成 misc;
        -- 先复制为 .png 临时文件再导入, 导入后删除临时文件
        local srcFilePath = src.filePath
        local tempFile = nil
        local srcFileName = src.item.fileName
        if not srcFileName:match("%.[^%.]+$") then
            tempFile = CS.System.IO.Path.Combine(
                CS.System.IO.Path.GetTempPath(),
                string.format("atlas_organizer_%s_%s.png", tostring(os.time()), tostring(src.item.id)))
            local okCopy, copyErr = pcall(function()
                CS.System.IO.File.Copy(src.filePath, tempFile, true)
            end)
            if not okCopy then
                if tempFile then pcall(function() CS.System.IO.File.Delete(tempFile) end) end
                stats.skippedGroups = stats.skippedGroups + 1
                fprint("[AtlasOrganizer] [跳过] 创建临时导入文件失败: " .. tostring(copyErr))
                return
            end
            srcFilePath = tempFile
            srcFileName = srcFileName .. ".png"
        end

        local ok, err = pcall(function()
            local resFolder = commonPkg:EnsurePathExists(COMMON_RES_PATH, true)
            -- 物理文件名经 GetUniqueName 去重, 直接使用带扩展名的文件名(保证导入为 image)
            local uniqueFileName = commonPkg:GetUniqueName(resFolder, srcFileName)
            local task = commonPkg:ImportResource(srcFilePath, COMMON_RES_PATH, uniqueFileName)
            local newItem = task:GetAwaiter():GetResult()
            newItem.exported = true
            stats.exportedItems = stats.exportedItems + 1
            stats.importedItems = stats.importedItems + 1
            stats.touchedPkgs[commonPkg] = true
            target = { pkg = commonPkg, item = newItem, nineSlice = false }
        end)

        if tempFile then
            pcall(function() CS.System.IO.File.Delete(tempFile) end)
        end

        if not ok or not target then
            stats.skippedGroups = stats.skippedGroups + 1
            fprint("[AtlasOrganizer] [跳过] 导入 Common 失败: " .. tostring(err))
            return
        end
    end

    -- 目标缺九宫格时先从最优副本迁入; 迁移失败则跳过整组, 不删除任何副本
    if not ensureNineSliceOnTarget(group, target, stats) then
        stats.skippedGroups = stats.skippedGroups + 1
        return
    end

    -- 组内其余条目改写引用到收拢目标并删除
    local details = {}
    for _, e in ipairs(entries) do
        if e.item ~= target.item then
            if replaceAndDelete(e, target.item, stats) then
                details[#details + 1] = string.format("[%s]%s→%s", e.pkg.name, e.item.id, COMMON_PKG_NAME)
            else
                details[#details + 1] = string.format("[%s]%s→失败", e.pkg.name, e.item.id)
            end
        end
    end

    stats.mergedGroups = stats.mergedGroups + 1
    fprint(string.format("[AtlasOrganizer] 跨包组收拢 [%s]%s%s 保留 %s%s，合并: %s",
        COMMON_PKG_NAME, target.item.path, target.item.fileName, target.item.id,
        target.nineSlice and "（九宫格）" or "", table.concat(details, "、")))
end

--- 一键清理全部包中的 MD5 重复图片
function M.clean()
    fprint("[AtlasOrganizer] ======== 一键清理重复图片 ========")
    fprint("[AtlasOrganizer] 正在扫描 (MD5 检测)...")

    local hashMap = buildMD5HashMap()

    local groups = {}
    for _, entries in pairs(hashMap) do
        if #entries > 1 then
            groups[#groups + 1] = { entries = entries }
        end
    end

    if #groups == 0 then
        fprint("[AtlasOrganizer] 未发现重复图片，无需清理")
        return
    end

    fprint(string.format("[AtlasOrganizer] 发现 %d 组重复图片，开始清理...", #groups))

    -- 查找 Common 包(跨包收拢目标)
    local commonPkg = nil
    for _, pkg in ipairs(utils.getAllPackages()) do
        if pkg.name == COMMON_PKG_NAME then
            commonPkg = pkg
            break
        end
    end

    local stats = {
        mergedGroups = 0,
        deletedItems = 0,
        rewrittenRefs = 0,
        movedItems = 0,
        importedItems = 0,
        exportedItems = 0,
        migratedNineSlice = 0,
        skippedGroups = 0,
        touchedPkgs = {},
    }

    for _, group in ipairs(groups) do
        -- 预取引用数/导出状态/九宫格(保留规则依赖)
        for _, e in ipairs(group.entries) do
            e.refCount = utils.getRefCount(e.item)
            e.exported = e.item.exported
            e.nineSlice = utils.hasNineSlice(e.item)
        end

        -- 分流: 组内条目是否跨包
        local crossPackage = false
        for i = 2, #group.entries do
            if group.entries[i].pkg ~= group.entries[1].pkg then
                crossPackage = true
                break
            end
        end

        if crossPackage then
            cleanCrossPackageGroup(group, commonPkg, stats)
        else
            cleanSamePackageGroup(group, stats)
        end
    end

    local pkgList = {}
    for pkg in pairs(stats.touchedPkgs) do pkgList[#pkgList + 1] = pkg end
    for _, pkg in ipairs(pkgList) do
        pcall(function() pkg:Save() end)
    end

    fprint(string.format(
        "[AtlasOrganizer] ======== 完成: 清理 %d 组 / 删除 %d 张 / 改写 %d 处引用 / 移动 %d 张 / 导入 %d 张 / 设导出 %d 张 / 迁移九宫格 %d 张 / 跳过 %d 组 / 保存 %d 个包 ========",
        stats.mergedGroups, stats.deletedItems, stats.rewrittenRefs,
        stats.movedItems, stats.importedItems, stats.exportedItems,
        stats.migratedNineSlice, stats.skippedGroups, #pkgList))
end

return M
