import { labels } from './verification.js';
import { session, request } from './api.js';
import { esc, button, kv, frame, show, empty, formatTime } from './ui.js';
import { mountains, icon, crest } from './art.js';
import { state, title } from './env.js';

const action = (r) =>
  r.action === 'player' ? (r.operationId ? '修改角色' : '查询角色') : labels[r.action] || r.action;
const result = (r) => ({ pending: '已受理', failed: '失败', success: '成功' })[r.result] || r.result;
const page = (label, id) => button(label, 'page', 'right', 'link', id);
const tile = (env) =>
  `<div class="tile row">${crest(env.zoneId)}<div class="grow"><div class="row">${button(env.name, 'detail', '', 'link', env.id)}${state(env)}</div><small>${esc(env.id)} · 区服 ${esc(env.zoneId)} · ${esc(env.version)}</small></div>${button('详情', 'detail', 'next', 'btn selected', env.id)}</div>`;
function metrics() {
  const envs = session.envs;
  const stats = [
    ['环境总数', 'stack', envs.length, '可见实例'],
    ['运行中', 'pulse', envs.filter((e) => e.status === 'running').length, '进程就绪'],
    ['维护中', 'shield', envs.filter((e) => e.maintenance).length, '目录维护'],
    ['异常环境', 'alert', envs.filter((e) => e.status === 'failed').length, '待排查'],
  ];
  return `<div class="card stats">${stats.map(([label, ico, count, sub]) => `<div class="row split"><div><strong>${label}</strong><b>${count}</b><small>${sub}</small></div><span>${icon(ico)}</span></div>`).join('')}</div>`;
}
function distribution() {
  const owners = new Map();
  for (const e of session.envs) {
    const tally = owners.get(e.owner) || { total: 0, ready: 0 };
    tally.total++;
    if (e.status === 'running') tally.ready++;
    owners.set(e.owner, tally);
  }
  return (
    `<section class="card"><div class="row split"><h2>运行分布</h2><small>按所有者 · 就绪 / 总数</small></div>` +
    (owners.size
      ? `<div class="bars">${Array.from(owners, ([name, row]) => `<div class="row nowrap"><strong>${esc(name)}</strong><progress value="${row.ready}" max="${row.total}" aria-label="${esc(name)} 就绪比例"></progress><code>${row.ready} / ${row.total}</code></div>`).join('')}</div>`
      : empty('尚无可统计的实例。')) +
    `</section>`
  );
}
function home() {
  const { me, envs, stars, history } = session;
  const failed = envs.filter((e) => e.status === 'failed').length;
  const common = envs.filter((e) => stars.has(e.id));
  const hour = new Date().getHours();
  const greeting = hour < 12 ? '早上好' : hour < 18 ? '下午好' : '晚上好';
  const hero = `<section class="hero">${mountains(document.body.classList.contains('night'))}<div class="welcome"><div class="eyebrow">FUFRAMEWORK ADMIN</div><h1>${greeting}，${esc(me.name)}</h1><p>${envs.length ? `共 ${envs.length} 个研发环境，${failed ? failed + ' 个异常待处理' : '当前无异常实例'}。` : '创建专属环境，或请项目成员向你共享。'}</p><div class="row">${failed ? button('查看异常', 'failures', 'alert', 'btn primary') : ''}${button('管理环境', 'page', 'box', failed ? 'btn' : 'btn primary', 'envs')}${failed ? '' : button('构建发布', 'page', 'send', 'btn', 'builds')}</div></div></section>`;
  const recent =
    `<section class="card"><div class="row split"><h2>最近动态</h2>${page('查看记录', 'audit')}</div>` +
    (history.length
      ? history
          .slice(0, 4)
          .map(
            (row, i) =>
              `<div class="row split recent">${button(`${row.account || row.envId || '系统'} · ${action(row)} · ${result(row)}`, 'record', 'history', 'link', i)}<small>${esc(formatTime(row.at))}</small></div>`,
          )
          .join('')
      : empty('目前没有操作记录。')) +
    `</section>`;
  return (
    hero +
    metrics() +
    `<div class="columns">${distribution()}${recent}</div>
 <section class="card"><div class="row split"><h2>${common.length ? '常用环境' : '最近更新'}</h2>${page('全部环境', 'envs')}</div>
 ${envs.length ? `<div class="pair tiles">${(common.length ? common : [...envs].sort((a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt)).slice(0, 2)).map(tile).join('')}</div>` : empty('在环境详情中设为常用后，可在这里快速打开。')}</section>`
  );
}
function monitor() {
  return (
    frame('服务监控', '显示上次刷新时的进程状态与目录维护标记。') +
    metrics() +
    `<section class="card"><h2>实例状态</h2>` +
    (session.envs.length
      ? session.envs
          .map(
            (e) =>
              `<div class="row split detail"><div class="row">${button(title(e), 'detail', '', 'link', e.id)}${state(e)}</div><div class="row"><code>${esc(e.version)}</code>${button('运行日志', 'logs', 'file', 'btn', e.id)}</div></div>`,
          )
          .join('')
      : empty('暂无可见实例。')) +
    `</section>`
  );
}
async function audit() {
  session.history = await request('audit');
  return (
    frame('操作审计', '按时间倒序展示最近可见的操作，点击记录查看工单。') +
    `<section class="card flush">${session.history.length ? `<div class="scroll"><table><thead><tr><th>时间</th><th>操作人</th><th>环境 / 账号</th><th>动作</th><th>结果</th><th class="sticky">记录</th></tr></thead><tbody>${session.history.map((r, i) => `<tr><td>${esc(formatTime(r.at))}</td><td>${esc(r.user)}</td><td>${esc(r.account || r.envId || '—')}</td><td>${esc(action(r))}</td><td>${esc(result(r))}</td><td class="sticky">${button('详情', 'record', '', 'link', i)}</td></tr>`).join('')}</tbody></table></div>` : empty('当前没有可见的操作记录。')}</section>`
  );
}
function record(index) {
  const r = session.history[index];
  show(
    '操作记录',
    kv('时间', formatTime(r.at)) +
      kv('操作人', r.user) +
      kv(r.account ? '目标账号' : '环境', r.account || r.envId) +
      kv('操作', action(r)) +
      kv('结果', result(r)) +
      (r.roleId ? kv('角色 ID', r.roleId) : '') +
      (r.commit ? kv('提交', r.commit) : '') +
      (r.config ? kv('配置快照', r.config) : '') +
      (r.operationId ? kv('工单号', r.operationId) : ''),
  );
}
const auditActions = { record };

export { home, monitor, audit, auditActions };
