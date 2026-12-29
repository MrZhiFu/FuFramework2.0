import { request, endpoint, session, canEdit } from './api.js';
import { title, findEnv } from './env.js';
import { icon } from './art.js';
import { $, esc, button, input, option, kv, frame, show, close, empty, toast } from './ui.js';

const maxLong = 9223372036854775807n;
const pageSize = 100;
const validId = (id) => typeof id === 'string' && /^[1-9][0-9]{0,18}$/.test(id) && BigInt(id) <= maxLong;
const noRole = '输入完整角色 ID，或从在线列表选择角色。';
function playerPage(id = '', role = '') {
  const envs = session.envs.filter((e) => e.status === 'running');
  session.player = null;
  // 刷新或跳转时，原目标若已停服，必须重新选择，不能自动切到另一个区服。
  session.target = id ? (envs.find((e) => e.id === id)?.id ?? '') : envs[0]?.id;
  return (
    frame('玩家编辑器', '选择目标研发环境，查询角色资料和背包快照。') +
    (envs.length
      ? `<form class="card row toolbar" id="lookup" data-act="query">
 <select id="target" required aria-label="目标环境">${session.target ? '' : option('', '原环境不可用，请重新选择')}${envs.map((e) => option(e.id, title(e), e.id === session.target)).join('')}</select>
 <label class="search grow">${icon('user')}<input id="role" placeholder="输入完整角色 ID" inputmode="numeric" value="${esc(role)}" required aria-label="角色 ID"></label>
 <button class="btn primary">${icon('search')}查询角色</button>${button('在线列表', 'online', 'pulse')}</form>
 <section class="card" id="snapshot">${empty(noRole)}</section>`
      : `<div class="card">${empty('暂无运行中的环境。请在研发环境页确认进程状态。')}</div>`)
  );
}
function resetPlayer() {
  session.target = $('target').value;
  session.player = null;
  $('snapshot').innerHTML = empty(noRole);
}
async function online(page) {
  const env = findEnv(session.target);
  const index = Number(page);
  const list = await request(endpoint(env, 'online?page=' + index));
  if (session.target !== env.id) return;
  show(
    '在线列表',
    `<h3>${esc(title(env))}</h3>` +
      (list.length
        ? list
            .map(
              (p) =>
                `<div class="row split detail">${button(p.roleId, 'pick', 'user', 'link', p.roleId)}<small>${esc(p.createTime)}</small></div>`,
            )
            .join('')
        : empty('本页没有在线角色。')) +
      `<div class="row split tools">${index ? button('上一页', 'online', 'left', 'btn', index - 1) : ''}<span>第 ${index + 1} 页</span>${list.length === pageSize ? button('下一页', 'online', 'right', 'btn', index + 1) : ''}</div>`,
  );
}
async function query() {
  resetPlayer();
  const id = $('role').value.trim();
  if (!validId(id)) throw new Error('请填写有效的正整数角色 ID，最长 19 位。');
  const env = findEnv(session.target);
  const p = await request(endpoint(env, 'player'), { roleId: id });
  if ($('target').value === env.id && $('role').value.trim() === id) snapshot(p, id);
}
function snapshot(p, id, tab = 'profile') {
  if (p.roleId !== id || !Number.isInteger(p.playerVersion) || !Number.isInteger(p.bagVersion) || !p.items)
    throw new Error('角色或版本信息不匹配，请重新查询。');
  session.player = p;
  $('snapshot').innerHTML =
    `<div class="row split"><div class="row"><span class="avatar large">${icon('user')}</span><div><h2>${esc(p.name)} <span class="badge ${p.online ? 'running' : 'stopped'}">${p.online ? '在线' : '离线'}</span></h2><small>${esc(title(findEnv(session.target)))} · ID ${esc(id)}</small></div></div>
 <div class="row">${button('重新读取', 'query', 'refresh')}${canEdit() && p.online ? button('踢下线', 'kick', '', 'btn danger') : ''}</div></div>
 <nav class="switch">${button('角色资料', 'section', 'user', 'link' + (tab === 'profile' ? ' active' : ''), 'profile')}${button('背包道具', 'section', 'cube', 'link' + (tab === 'bag' ? ' active' : ''), 'bag')}</nav>
 <div class="columns"><div>${kv('等级', p.level)}${kv('头像编号', p.avatar)}${kv('资料版本', p.playerVersion)}${kv('背包版本', p.bagVersion)}</div>
 <div>${tab === 'bag' ? inventory(p) : ''}${canEdit() ? editor(p, tab) : empty('当前账号仅可查看。')}</div></div>`;
}
function inventory(p) {
  const items = Object.entries(p.items);
  return `<h3>持有道具 · ${items.length}</h3><div class="stock">${items.length ? items.map(([id, count]) => kv('道具 ' + id, count)).join('') : empty('背包暂无道具。')}</div>`;
}
function editor(p, tab) {
  const profile = tab === 'profile';
  const ticket = Array.from(crypto.getRandomValues(new Uint8Array(16)), (v) => v.toString(16).padStart(2, '0')).join(
    '',
  );
  const number = 'type="number" min="1" max="4294967295" step="1"';
  const fields = profile
    ? input('level', '新等级', number + ` placeholder="${esc(p.level)}"`) +
      input('avatar', '新头像编号', number + ` placeholder="${esc(p.avatar)}"`)
    : input('itemId', '道具编号', 'type="number" min="1" max="2147483647" required') +
      input('delta', '变动数量', 'type="number" required placeholder="正数发放，负数回收"');
  return `<form data-act="review" data-val="${tab}"><h3>${profile ? '修改资料 · 留空保留原值' : '增减道具'}</h3><div class="pair">${fields}</div>
 ${input('operationId', '工单号', `maxlength="64" required value="${ticket}" autocomplete="off"`)}
 <label>操作原因<textarea name="reason" maxlength="256" required rows="2" placeholder="填写具体原因，勿输入密码或令牌"></textarea></label>
 <button class="btn primary">${icon('check')}预览变更</button></form>`;
}
function review(tab, form) {
  const p = session.player;
  const env = findEnv(session.target);
  const { operationId, reason, level, avatar, itemId, delta } = Object.fromEntries(new FormData(form));
  if (!/^[\w-]{1,64}$/.test(operationId) || !reason.trim())
    throw new Error('请填写操作原因和工单号，工单号只允许英文字母、数字、短横线和下划线。');
  const body = {
    roleId: p.roleId,
    operationId,
    reason: reason.trim(),
    version: tab === 'profile' ? p.playerVersion : p.bagVersion,
  };
  let diff = '';
  if (tab === 'profile') {
    for (const [field, name, value] of [
      ['level', '等级', level],
      ['avatar', '头像编号', avatar],
    ]) {
      if (value && Number(value) !== p[field]) {
        body[field] = Number(value);
        diff += kv(name, `${p[field]} → ${body[field]}`);
      }
    }
    if (!diff) throw new Error('资料未改变，请填写新等级或新头像编号。');
  } else {
    body.itemId = Number(itemId);
    body.delta = Number(delta);
    if (!Number.isSafeInteger(body.delta) || !body.delta)
      throw new Error('变动数量须为非零整数，绝对值不超过 ' + Number.MAX_SAFE_INTEGER + '。');
    // 道具总数由服务端以十进制字符串返回，预览同样按长整数运算。
    const before = BigInt(p.items[body.itemId] ?? 0);
    const after = before + BigInt(body.delta);
    if (after < 0n || after > maxLong) throw new Error('变动后数量超出库存允许范围。');
    diff = kv('道具 ' + body.itemId, `${before} → ${after}（${body.delta > 0 ? '+' : ''}${body.delta}）`);
  }
  show(
    '变更预览',
    kv('环境', title(env)) +
      kv('角色', `${p.name} · ${p.roleId}`) +
      kv('操作人', session.me.name) +
      `<div class="changes">${diff}</div>` +
      kv('存档版本', body.version) +
      kv('工单号', operationId) +
      kv('原因', body.reason) +
      '<p class="warn">提交将直接修改存档。网络中断请使用本工单原样重试。</p>',
    button('确认提交', 'commit', '', 'btn primary'),
    false,
  );
  $('panel').commit = async () => {
    const result = await request(endpoint(env, 'player'), body);
    snapshot(result, p.roleId, tab);
    close();
    toast('工单已确认，已读取最新存档。');
  };
}
function kick() {
  const env = findEnv(session.target);
  const { name, roleId } = session.player;
  show(
    '确认踢下线',
    kv('环境', title(env)) + kv('角色', `${name} · ${roleId}`),
    button('确认踢下线', 'commit', '', 'btn danger'),
    false,
  );
  $('panel').commit = async () => {
    await request(endpoint(env, 'kick'), { roleId });
    close();
    toast('踢下线请求已确认。');
    await query();
  };
}
const playerActions = {
  query,
  online,
  kick,
  review,
  section: (tab) => snapshot(session.player, session.player.roleId, tab),
  pick: (id) => {
    close();
    $('role').value = id;
    return query();
  },
};

export { playerPage, playerActions, resetPlayer, validId, query };
