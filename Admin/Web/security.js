import { request, session } from './api.js';
import { esc, button, input, option, show, close, empty, frame, formatTime, toast, kv } from './ui.js';

export const roles = { admin: '项目管理员', developer: '开发', qa: '测试', design: '策划', viewer: '只读' };
const methods = { local: '本机启动器', password: '账号密码', otp: '密码 + 动态码' };
const sections = { users: '账号管理', roles: '角色权限', sessions: '在线会话', events: '登录日志', profile: '个人安全' };
export const code = input('code', '动态验证码', 'required inputmode="numeric" autocomplete="one-time-code" maxlength="6" placeholder="验证器中的 6 位数字" pattern="[0-9]{6}"');
const current = input('current', '当前密码', 'required type="password" autocomplete="current-password" maxlength="128"');
export function passwordFields(minimum = session.me.passwordMin) {
  const min = esc(minimum);
  return input('password', '新密码', `required type="password" autocomplete="new-password" minlength="${min}" maxlength="128" placeholder="${min} 至 128 位"`) +
    input('confirm', '确认密码', 'required type="password" autocomplete="new-password" maxlength="128"');
}
const status = (ok, yes, no) => `<span class="badge ${ok ? 'running' : 'failed'}">${ok ? yes : no}</span>`;

function table(headers, rows) {
  return `<section class="card flush">${rows.length ? `<div class="scroll"><table><thead><tr>${headers.map(h => `<th>${h}</th>`).join('')}</tr></thead><tbody>${rows.map(row => `<tr>${row.map(cell => `<td>${cell}</td>`).join('')}</tr>`).join('')}</tbody></table></div>` : empty('暂无记录。')}</section>`;
}
function privileges() {
  return table(['角色', '环境可见范围', '运维与配置发布', '玩家数据', '整服构建 / 账号管理'],
    Object.entries(roles).map(([id, label]) => {
      if (id === 'admin') return [label, '全部', '全部环境', '读写', '允许'];
      if (id === 'viewer') return [label, '本人及获分享', '只读', '只读', '无'];
      return [label, '本人及获分享', '新建及管理本人环境', '可见环境读写', '无'];
    }));
}
function personal() {
  const me = session.me;
  return `<section class="card">${kv('我的账号', me.name)}${kv('当前角色', roles[me.role])}
    <div class="row split detail"><span>登录密码</span>${button('修改密码', 'password', 'shield')}</div>
    <div class="row split detail"><span>动态验证码</span>${me.hasOtp ? '已绑定' : me.hasPassword ? button('绑定验证器', 'begin', 'plus') : '请先设置密码'}</div>
    <p class="muted">改密和绑定验证器后，所有设备都需要重新登录。</p></section>`;
}
async function content(id) {
  if (id === 'roles') return privileges();
  if (id === 'profile') return personal();
  const rows = await request('security/' + id);
  if (id === 'events') return table(['登录时间', '账号', '来源 IP', '登录方式', '结果'],
    rows.map(r => [esc(formatTime(r.at)), esc(r.name || '未知账号'), esc(r.ip), methods[r.method], status(r.success, '成功', '失败')]));
  if (id === 'sessions') return table(['账号', '来源 IP', '登录方式', '登录时间', '到期时间', '操作'],
    rows.map(r => [esc(r.name), esc(r.ip), methods[r.method], esc(formatTime(r.at)), esc(formatTime(r.end * 1000)),
      button(r.id === session.me.id ? '退出当前设备' : '强制下线', 'revoke', '', 'link', r.id)]));
  session.accounts = rows;
  return table(['账号', '角色', '状态', '密码', '动态码', '管理'],
    rows.map((r, i) => [
      esc(r.name) + (r.local ? ' · 本机' : ''), roles[r.role], status(r.enabled, '启用', '停用'),
      r.hasPassword ? '已设置' : '待设置', r.hasOtp ? '已绑定' : '未绑定',
      r.name === session.me.name ? button('个人安全', 'section', '', 'link', 'profile') :
        `<div class="row">${r.local ? '' : button('编辑', 'editAccount', '', 'link', i)}
        ${button('重置密码', 'resetPassword', '', 'link', i)}
        ${button(r.hasOtp ? '重置验证器' : '分配验证器', 'renew', '', 'link', i)}</div>`,
    ]));
}
export async function security() {
  const admin = session.me.role === 'admin';
  const id = session.section ||= admin ? 'users' : 'profile';
  const tabs = Object.entries(sections).filter(([key]) => admin || key !== 'users')
    .map(([key, label]) => button(label, 'section', '', 'btn' + (key === id ? ' selected' : ''), key)).join('');
  return frame('系统管理', admin ? '管理团队权限，查看登录记录和有效会话。' : '查看角色权限，管理个人登录与安全设置。',
    id === 'users' ? button('新建账号', 'createAccount', 'plus', 'btn primary') : '') +
    `<div class="row security-tabs">${tabs}</div>` + await content(id);
}
function prompt(title, op, fields, target = '', submit = '确认') {
  show(title, `<form data-act="changeAccount" data-val="${op}" id="securityForm">
    <input type="hidden" name="target" value="${esc(target)}">${fields}</form>`,
    `<button form="securityForm" class="btn primary">${submit}</button>`, false);
}
function roleField(role) {
  return `<label>角色<select name="role">${Object.entries(roles).map(([id, label]) => option(id, label, id === role)).join('')}</select></label>`;
}
const warning = '<p class="muted">保存后，该账号的所有设备都将退出登录。</p>';
async function changeAccount(op, form) {
  const data = Object.fromEntries(new FormData(form));
  if (data.password !== data.confirm) throw new Error('两次密码输入不一致。');
  delete data.confirm;
  if (op === 'edit') data.enabled = !!data.enabled;
  if (op === 'revoke') data.id = data.target;
  else if (data.target) data.name = data.target;
  delete data.target;
  const result = await request('security/' + op, data);
  close();
  if (result.signedOut) {
    window.dispatchEvent(new Event('session-ended'));
    return toast('会话已结束，请重新登录。');
  }
  if (result.key) {
    const key = `<p class="otp-key">${esc(result.key)}</p>`;
    if (op === 'begin') {
      prompt('绑定验证器', 'bind', '<p>在验证器中手动添加基于时间的密钥，5 分钟内输入动态码。</p>' + key + code);
      return;
    }
    await session.refresh().catch(e => toast(e.message));
    if (!session.me) return;
    show('分配验证器 · ' + data.name, '<p>密钥只显示一次。请与密码分开，通过受保护的渠道交给本人录入验证器。</p>' + key, '', false);
    return;
  }
  await session.refresh();
  toast('操作成功');
}
export const securityActions = {
  section: id => {
    session.section = id;
    return session.refresh();
  },
  createAccount: () => prompt('新建账号', 'create',
    input('name', '账号', 'required autocomplete="off" maxlength="64" placeholder="英文、数字、点、下划线或短横线"') +
    roleField('viewer') + passwordFields() + (session.me.production ? '<p>创建后将显示验证器密钥。</p>' : ''), '', '创建'),
  editAccount: i => {
    const user = session.accounts[i];
    prompt('编辑账号 · ' + user.name, 'edit', roleField(user.role) +
      `<label class="row"><input type="checkbox" name="enabled" ${user.enabled ? 'checked' : ''}>启用账号</label>` + warning, user.name, '保存');
  },
  resetPassword: i => prompt('重置密码 · ' + session.accounts[i].name, 'reset', passwordFields() + warning, session.accounts[i].name),
  renew: i => prompt('分配验证器 · ' + session.accounts[i].name, 'renew',
    '<p>新密钥将替换原有密钥。下次密码登录需要输入动态码。</p>' + warning, session.accounts[i].name),
  password: () => prompt('设置登录密码', 'password', current + passwordFields() + warning),
  begin: () => prompt('验证身份', 'begin', current, '', '下一步'),
  revoke: id => prompt('结束会话', 'revoke', '<p>此设备将立即失去访问权限，继续使用需重新登录。</p>', id, '确认下线'),
  changeAccount,
};
