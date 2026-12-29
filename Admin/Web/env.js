import { request, endpoint, session, owned, canEdit } from './api.js';
import { $, esc, button, input, option, kv, frame, show, close, empty, toast, formatTime } from './ui.js';
import { icon, crest } from './art.js';

import { source } from './source.js';

const labels = { running: '运行中', starting: '启动中', stopped: '已停止', failed: '异常' };
const actions = {
  start: '启动',
  stop: '停止',
  restart: '重启',
  deploy: '重新部署',
  hotfix: '代码热更',
  program: 'Git 构建',
  config: '配置热更',
  configRollback: '回滚配置',
  rollback: '回滚',
  maintenance: '维护设置',
  share: '后台授权',
};
const impacts = {
  configRollback: '仅切换到上一份配置，玩家保持在线。',
  share: '仅调整后台权限。获授权的成员按角色查看环境或执行 GM 操作，游戏内选服不受影响。',
  start: '启动游戏进程。',
  stop: '停止进程后玩家将断线，暂时无法登录。',
  restart: '当前在线玩家将断线，重启完成后可重新登录。',
  deploy: '使用所选版本及随包配置重新启动，独立配置将被替换，在线玩家将断线。',
  hotfix: '向运行中的进程加载指定版本。',
  rollback: '将切换回上一版本，在线玩家将断线。',
};
const title = (e) => `${e.id} · ${e.name}（区服 ${e.zoneId}）`;
const findEnv = (id) => {
  const env = session.envs.find((e) => e.id === id);
  if (!env) throw new Error('环境不可见，请刷新。');
  return env;
};
const state = (e) =>
  `<span class="badge ${Object.hasOwn(labels, e.status) ? e.status : ''}">${esc(labels[e.status] || '未知')}</span>${e.maintenance ? '<span class="badge starting">维护</span>' : ''}`;
const createButton = () => (canEdit() ? button('新建环境', 'create', 'plus', 'btn primary') : '');
function listPage() {
  const { query, owner, status } = session.filters;
  return (
    frame('研发环境', '同一网关下的成员可进入开放区服。后台权限单独分配。', createButton()) +
    `<div class="card flush"><div class="toolbar row">
 <label class="search">${icon('search')}<input id="query" placeholder="搜索环境名称、编号或区服" value="${esc(query)}" aria-label="搜索环境"></label>
 <select id="owner" aria-label="归属">${option('', '全部归属')}${option('mine', '我的环境', owner === 'mine')}${option('shared', '分享给我', owner === 'shared')}${Array.from(new Set(session.envs.map((e) => e.owner)), (n) => option('@' + n, n, owner === '@' + n)).join('')}</select>
 <select id="status" aria-label="状态">${option('', '全部状态')}${Object.entries({ ...labels, maintenance: '维护中' })
   .map(([k, v]) => option(k, v, status === k))
   .join('')}</select>
 ${button('重置', 'reset')}<div class="grow"></div>${canEdit() ? button('批量重启', 'batch', 'refresh') : ''}${button('切换行高', 'density', 'filter', 'icon-only')}</div>
 <div id="records"></div></div>`
  );
}
function renderTable() {
  const { query, owner, status } = (session.filters = {
    query: $('query').value,
    owner: $('owner').value,
    status: $('status').value,
  });
  const rows = session.envs.filter(
    (e) =>
      title(e).toLowerCase().includes(query.toLowerCase().trim()) &&
      (!owner ||
        (owner === 'mine'
          ? e.owner === session.me.name
          : owner === 'shared'
            ? e.sharedWith.includes(session.me.name)
            : owner === '@' + e.owner)) &&
      (!status || (status === 'maintenance' ? e.maintenance : e.status === status)),
  );
  const select = canEdit();
  $('records').innerHTML = rows.length
    ? `<div class="scroll"><table><thead><tr>${select ? '<th><input id="selectAll" aria-label="全选当前列表" type="checkbox"></th>' : ''}<th>环境名称 / 编号</th><th>状态</th><th>当前版本</th><th>所有者</th><th>更新时间</th><th class="sticky">操作</th></tr></thead>
 <tbody>${rows
   .map(
     (
       e,
     ) => `<tr>${select ? `<td><input aria-label="选择 ${esc(e.id)}" type="checkbox" name="selected" value="${esc(e.id)}"></td>` : ''}
 <td><div class="row nowrap">${crest(e.zoneId)}<div>${button(e.name, 'detail', '', 'link', e.id)}<small>${esc(e.id)} · 区服 ${esc(e.zoneId)}</small></div></div></td>
 <td>${state(e)}</td><td><code>${esc(e.version)}</code></td><td>${esc(e.owner)}</td><td>${esc(formatTime(e.updatedAt))}</td>
 <td class="sticky">${button('详情', 'detail', '', 'link', e.id)} ${button('运行日志', 'logs', 'file', 'icon-only', e.id)}</td></tr>`,
   )
   .join('')}</tbody></table></div><p class="foot">共 ${rows.length} 个环境</p>`
    : empty(session.envs.length ? '未找到匹配的环境，试试清除筛选条件。' : '暂无可见环境，请创建或联系所有者共享。');
}
function detail(id) {
  const env = findEnv(id);
  const active = env.status === 'running';
  const ops = active ? ['restart', 'stop', 'hotfix'] : ['start'];
  if (env.status === 'failed') ops.push('stop');
  if (active && !env.maintenance) {
    ops.push('config');
    if (env.previousConfig) ops.push('configRollback');
  }
  if (session.me.role === 'admin') ops.push('program');
  ops.push('deploy');
  if (env.previousVersion) ops.push('rollback');
  ops.push('maintenance', 'share');
  show(
    '环境详情',
    `<div class="row">${crest(env.zoneId)}<div class="grow"><h2>${esc(title(env))}</h2>${state(env)}</div>${button(session.stars.has(id) ? '移除常用' : '设为常用', 'favorite', 'star', session.stars.has(id) ? 'btn selected' : 'btn', id)}</div>` +
      kv('所有者', env.owner) +
      kv('后台授权', env.sharedWith.join('、') || '未共享') +
      kv('运行节点', env.node) +
      kv('程序分支', env.branch || '—') +
      kv('配置版本', env.configCommit?.slice(0, 12) || '随程序发布') +
      kv('配置分支偏好', env.sourceRef || '—') +
      kv('当前版本', env.version) +
      kv('上一版本', env.previousVersion || '无') +
      kv('更新时间', formatTime(env.updatedAt)) +
      `<div class="row tools">${button('运行日志', 'logs', 'file', 'btn', id)}${active ? button('玩家编辑器', 'player', 'user', 'btn', id) : ''}</div>` +
      (owned(env)
        ? `<h3>环境操作</h3><div class="row">${ops.map((op) => button(actions[op], 'op', '', op === 'stop' ? 'btn danger' : 'btn', op)).join('')}</div>`
        : '<p class="muted">当前账号没有环境运维权限。</p>'),
  );
  $('panel').dataset.id = id;
}
async function logs(id) {
  const env = findEnv(id);
  const { lines } = await request(endpoint(env, 'logs'));
  show(
    '运行日志',
    `<h3>${esc(title(env))}</h3>${lines.length ? '<pre id="log"></pre>' : empty('暂无日志。')}`,
    button('重新读取', 'logs', 'refresh', 'btn', id),
  );
  if (lines.length) $('log').textContent = lines.join('\n');
}
const shares = (env) =>
  input(
    'sharedWith',
    '后台授权给（账号名，逗号分隔）',
    `value="${esc(env?.sharedWith.join(', '))}" placeholder="留空则不共享"`,
  );
const versions = (items) =>
  `<label>构建版本<select required name="version">${items.map(({ version, branch, commit }) => option(version, [version, branch, commit?.slice(0, 10)].filter(Boolean).join(' · '))).join('')}</select></label>`;
const nextButton = '<button form="edit" class="btn primary">预览变更</button>';
async function create() {
  const items = await request('artifacts');
  if (!items.length) throw new Error('暂无可用构建，请先发布服务端构建产物。');
  show(
    '新建环境',
    `<form id="edit" data-act="preview">${input('name', '环境名称', 'required maxlength="64"')}${versions(items)}${shares()}</form>`,
    nextButton,
  );
}
async function buildsPage() {
  const items = await request('artifacts');
  const envs = session.envs.filter(owned);
  return (
    frame('构建发布', '服务器构建按提交归档，配置热更请从环境详情进入。',
      (session.me.role === 'admin' ? button('Git 构建', 'source', 'branch', 'btn primary') : '') + createButton()) +
    `<section class="card"><h2>可用构建 · ${items.length}</h2>` +
    (items.length
      ? items
          .map(
            (item) =>
              `<div class="row split detail"><div class="row">${icon('cube')}<div><code>${esc(item.version)}</code><small>${esc([item.branch, item.commit?.slice(0, 10), item.dirty ? '含本地改动' : ''].filter(Boolean).join(' · '))}</small></div></div>${envs.length ? button('选择环境', 'release', 'send', 'btn', item.version) : ''}</div>`,
          )
          .join('')
      : empty('暂无构建，请检查构建产物目录。')) +
    `</section>`
  );
}
function release(version, buttonEl) {
  show(
    '发布构建',
    `<form id="edit" data-act="preview"><input name="version" type="hidden" value="${esc(version)}">${kv('构建版本', version)}
 <label>目标环境<select name="target" required>${session.envs
   .filter(owned)
   .map((e) => option(e.id, title(e), e.id === buttonEl.dataset.env))
   .join('')}</select></label>
 <label>发布方式<select name="op">${option('deploy', actions.deploy)}${option('hotfix', actions.hotfix)}</select></label></form>`,
    nextButton,
  );
}
async function operation(op) {
  const env = findEnv($('panel').dataset.id);
  if (op === 'program') return source(env, false, true);
  if (op === 'config') return source(env);
  let fields = '';
  if (op === 'share') fields = shares(env);
  else if (op === 'deploy' || op === 'hotfix') {
    const items = await request('artifacts');
    if (!items.length) throw new Error('暂无构建产物。');
    fields = versions(items);
  } else return confirmAction(env, op, op === 'maintenance' ? { maintenance: !env.maintenance } : {});
  show(
    actions[op],
    `<h3>${esc(title(env))}</h3><form id="edit" data-act="preview"><input name="target" type="hidden" value="${esc(env.id)}"><input name="op" type="hidden" value="${op}">${fields}</form>`,
    nextButton,
  );
}
function preview(_, form) {
  const { target, op, sharedWith, version, name } = Object.fromEntries(new FormData(form));
  const body = {};
  if (sharedWith !== undefined)
    body.sharedWith = [
      ...new Set(
        sharedWith
          .split(/[,，]/)
          .map((v) => v.trim())
          .filter(Boolean),
      ),
    ];
  if (version) body.version = version;
  if (name !== undefined) {
    if (!name.trim()) throw new Error('请填写环境名称。');
    body.name = name.trim();
  }
  confirmAction(target ? findEnv(target) : null, op, body);
}
function confirmAction(env, op, body) {
  if (op === 'hotfix' && env.status !== 'running') throw new Error('仅运行中的环境可以进行热更。');
  const target = env ? title(env) : body.name;
  const name = env ? actions[op] : '创建并启动';
  const version = op === 'rollback' ? env.previousVersion : body.version;
  let html = kv('目标环境', target) + kv('操作人', session.me.name);
  if (version) html += kv('版本', env ? `${env.version} → ${version}` : version);
  if (body.sharedWith) html += kv('后台授权范围', body.sharedWith.join('、') || '不共享');
  if (op === 'maintenance') html += kv('目录状态', body.maintenance ? '开启维护' : '结束维护');
  if (impacts[op]) html += `<p class="warn">${impacts[op]}</p>`;
  show(`确认${name}`, html, button('确认' + name, 'commit', '', 'btn primary'), false);
  $('panel').commit = async () => {
    try {
      await request(env ? endpoint(env, op) : 'environments', body);
    } catch (error) {
      if (env || !session.me || error.name === 'AbortError') throw error;
      // 启动失败时仍可能保留新实例，避免直接重试造成重复分配。
      close();
      throw new Error(error.message + ' 请刷新环境列表，核对是否已分配区服。');
    }
    close();
    toast(name + '已完成');
    await session.refresh();
  };
}
function batch() {
  const targets = Array.from(document.querySelectorAll('[name=selected]:checked'), (el) => findEnv(el.value));
  if (!targets.length) throw new Error('请先选择要重启的环境。');
  const valid = targets.filter((e) => owned(e) && e.status === 'running');
  show(
    '批量重启预览',
    targets
      .map((e) => kv(title(e), valid.includes(e) ? '重启' : owned(e) ? '跳过 · 未运行' : '跳过 · 无权限'))
      .join('') + `<p class="warn">${impacts.restart}</p>`,
    valid.length ? button('确认重启 ' + valid.length + ' 个环境', 'commit', '', 'btn primary') : '',
    false,
  );
  $('panel').commit = async () => {
    const results = [];
    for (const env of valid) {
      if (!session.me) return;
      $('caption').textContent = `正在重启 ${results.length + 1} / ${valid.length}`;
      try {
        await request(endpoint(env, 'restart'), {});
        results.push(kv(env.id, '已重启'));
      } catch (e) {
        if (!session.me) throw e;
        results.push(kv(env.id, e.message));
        if (e.name === 'AbortError') break;
      }
    }
    try {
      await session.refresh();
    } finally {
      if (session.me) show('批量执行结果', results.join(''), '', false);
    }
  };
}
const envActions = {
  source: () => source(null),
  fetchProgram: (id) => source(findEnv(id), true, true),
  fetchRefs: (id) => source(id ? findEnv(id) : null, true),
  detail,
  logs,
  release,
  batch,
  preview,
  op: operation,
  create,
  commit: () => $('panel').commit(),
  reset: () => {
    $('query').value = $('owner').value = $('status').value = '';
    renderTable();
  },
  favorite: (id) => {
    if (session.stars.has(id)) session.stars.delete(id);
    else session.stars.add(id);
    detail(id);
    session.repaint();
  },
};

export { envActions, listPage, renderTable, buildsPage, state, title, findEnv, createButton };
