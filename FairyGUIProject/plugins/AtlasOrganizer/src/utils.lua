-- AtlasOrganizer 工具函数模块
-- 提供所有功能共用的基础工具方法

---@type CS.FairyEditor.App
local App = App

local M = {}

--- 获取所有包（排除 Launcher）
---@return table FPackage[]
function M.getAllPackages()
    local pkgs = {}
    local allPackages = App.project.allPackages
    for i = 0, allPackages.Count - 1 do
        local pkg = allPackages[i]
        if pkg.name ~= "Launcher" then
            pkgs[#pkgs + 1] = pkg
        end
    end
    return pkgs
end

--- 获取包的 package.xml 文件路径
---@param pkg FPackage
---@return string
function M.getPackageXmlPath(pkg)
    return App.project.basePath .. "/assets/" .. pkg.name .. "/package.xml"
end

--- 读取文件内容，不存在返回 nil
---@param path string
---@return string|nil
function M.readFileText(path)
    if CS.System.IO.File.Exists(path) then
        return CS.System.IO.File.ReadAllText(path)
    end
    return nil
end

--- 获取图片资源的磁盘文件路径
---@param pkg FPackage
---@param item FPackageItem
---@return string
function M.getImageFilePath(pkg, item)
    return App.project.basePath .. "/assets/" .. pkg.name .. item.path .. item.fileName
end

--- 判断路径是否应排除扫描（示例、效果图等非正式资源）
---@param path string
---@return boolean
function M.isExcludedPath(path)
    if string.find(path, "示例") then return true end
    if string.find(path, "效果图") then return true end
    if string.find(path, "示意图") then return true end
    if string.find(path, "设计图") then return true end
    return false
end

--- 查询资源被引用次数
---@param item FPackageItem
---@return number
function M.getRefCount(item)
    local query = CS.FairyEditor.DependencyQuery()
    query:QueryReferences(App.project, item:GetURL())
    local refs = query.references
    if refs then return refs.Count end
    return 0
end

--- 图片条目是否设置了九宫格(缩放设置为 9grid 或存在有效网格)
---@param item FPackageItem
---@return boolean
function M.hasNineSlice(item)
    local ok, result = pcall(function()
        local asset = item:GetAsset()
        if not asset then return false end
        if string.lower(tostring(asset.scaleOption)) == "9grid" then
            return true
        end
        local rect = asset.scale9Grid
        return rect.width > 0 or rect.height > 0
    end)
    if not ok then
        fprint(string.format("[AtlasOrganizer] [警告] 读取图片属性失败, 按非九宫格处理: %s - %s",
            item.fileName, tostring(result)))
        return false
    end
    return result == true
end

--- 把源条目的九宫格设置复制到目标条目(目标条目作为保留项接管引用)
---@param srcItem FPackageItem 已设置九宫格的源条目
---@param dstItem FPackageItem 需要继承九宫格的目标条目
---@return boolean 是否成功
---@return string|nil 失败原因
function M.copyNineSliceSettings(srcItem, dstItem)
    local ok, err = pcall(function()
        local srcAsset = srcItem:GetAsset()
        local dstAsset = dstItem:GetAsset()
        if not srcAsset or not dstAsset then
            error("图片资源未加载")
        end
        local rect = srcAsset.scale9Grid
        dstAsset.scaleOption = "9grid"
        dstAsset.scale9Grid = CS.UnityEngine.Rect(rect.x, rect.y, rect.width, rect.height)
        dstAsset.gridTile = srcAsset.gridTile
        dstItem:SetChanged()
        dstItem:Touch()
    end)
    return ok, err
end

--- 候选条目是否优于当前保留项(保留规则: 九宫格 > 引用多 > 已导出 > 序号早)
---@param candidate table {nineSlice=boolean, refCount=number, exported=boolean}
---@param currentKeep table 同结构
---@return boolean
function M.isBetterKeep(candidate, currentKeep)
    local candidateNineSlice = candidate.nineSlice == true
    local keepNineSlice = currentKeep.nineSlice == true
    if candidateNineSlice ~= keepNineSlice then
        return candidateNineSlice
    end
    if candidate.refCount ~= currentKeep.refCount then
        return candidate.refCount > currentKeep.refCount
    end
    if candidate.exported ~= currentKeep.exported then
        return candidate.exported
    end
    return false
end

--- 删除条目, 包内仍有其他条目引用同一物理文件时保留该文件
--- DeleteItem 会把图片文件一并删掉: 同文件多ID的组删除一条后, 保留条目仍引用
--- 同一文件, 需快照写回; 若无任何条目引用, 文件必须随条目删除,
--- 否则残留文件会在编辑器刷新时被重新导入, 已删条目复活。
---@param pi FPackageItem
---@param filePath string 该条目的物理文件路径
---@return boolean
function M.deleteItemKeepFile(pi, filePath)
    local pkg = pi.owner
    if not pkg then return false end

    local bytes = nil
    if CS.System.IO.File.Exists(filePath) then
        local ok, data = pcall(function()
            return CS.System.IO.File.ReadAllBytes(filePath)
        end)
        if ok then bytes = data end
    end

    local ok, err = pcall(function() pkg:DeleteItem(pi) end)
    if not ok then
        fprint("[AtlasOrganizer] 删除条目失败: " .. tostring(err))
        return false
    end

    if bytes and not CS.System.IO.File.Exists(filePath) then
        -- 仅当包内仍有其他条目引用同一物理文件时才写回快照
        local items = pkg.items
        for i = 0, items.Count - 1 do
            local item = items[i]
            if item ~= pi and item.type == "image" and M.getImageFilePath(pkg, item) == filePath then
                pcall(function() CS.System.IO.File.WriteAllBytes(filePath, bytes) end)
                break
            end
        end
    end
    return true
end

--- 保存本轮涉及的包，使用快照避免保存回调改变遍历范围
---@param touchedPkgs table<CS.FairyEditor.FPackage, boolean>
---@return integer 成功包数
---@return integer 失败包数
function M.saveTouchedPackages(touchedPkgs)
    local pkgList = {}
    for pkg in pairs(touchedPkgs) do pkgList[#pkgList + 1] = pkg end

    local failed = 0
    for _, pkg in ipairs(pkgList) do
        local ok, err = pcall(function() pkg:Save() end)
        if not ok then
            failed = failed + 1
            fprint(string.format("[AtlasOrganizer] 保存失败: [%s] %s", pkg.name, tostring(err)))
        end
    end
    return #pkgList - failed, failed
end

--- 按 sortKey 排序后输出结果列表
---@param title string 标题
---@param rows table[] {sortKey, text}
function M.showResult(title, rows)
    table.sort(rows, function(a, b) return a.sortKey < b.sortKey end)
    fprint("========== " .. title .. " (共 " .. #rows .. " 条) ==========")
    for _, row in ipairs(rows) do
        fprint(row.text)
    end
    fprint("========== 结束 ==========")
end

return M