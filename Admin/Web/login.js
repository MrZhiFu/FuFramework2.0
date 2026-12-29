import { brand, icon } from './art.js';
import { $, button, esc, input } from './ui.js';
import { passwordFields, code } from './security.js';

const environments = {
  local: {
    label: '本机开发环境',
    intro: '使用本机账号登录，或通过桌面快捷方式直接进入。',
    hint: '也可从 Unity 的「服务器 → 打开管理后台」进入',
  },
  team: {
    label: '团队测试环境',
    intro: '使用管理员为你分配的个人账号登录。',
    hint: '没有账号或忘记密码，请联系项目管理员',
  },
  production: {
    label: '正式生产环境',
    intro: '请使用生产账号、密码和验证器动态码登录。',
    hint: '会话最长 8 小时，操作将影响正式数据',
  },
};

export function environment(mode) {
  return `<b class="environment ${esc(mode)}">${environments[mode].label}</b>`;
}

function card(mode, title, intro, content) {
  $('app').innerHTML = `<main class="login"><section class="card">
    <div class="row split login-heading">${brand}${mode ? environment(mode) : ''}</div>
    <h1>${title}</h1><p class="muted">${intro}</p>${content}
  </section></main>`;
}
const submit = label => `<button class="btn primary">${label} ${icon('arrow')}</button>`;

export function loginPage(mode) {
  const production = mode === 'production';
  const { intro, hint } = environments[mode];
  card(mode, '登录管理后台', intro, `<form data-act="login">
    ${input('name', '账号', 'id="account" autocomplete="username" maxlength="64" required placeholder="输入账号"')}
    ${input('password', '密码', 'type="password" autocomplete="current-password" maxlength="128" required placeholder="输入密码"')}
    <div id="otp" ${production ? '' : 'hidden'}>${production ? code : ''}</div>
    ${production ? '' : '<label class="row"><input type="checkbox" name="remember">在此设备上记住我 7 天</label>'}
    ${submit('进入工作台')}<small>${hint}</small>
  </form>`);
  $('account').focus();
}

export function promptCode() {
  $('otp').innerHTML = code;
  $('otp').hidden = false;
  $('otp').querySelector('input').focus();
}

export function setupPage(mode, options) {
  const local = mode === 'local';
  const production = mode === 'production';
  if (!options.canSetup) {
    const text = local
      ? '请双击桌面的「FuFramework 管理后台」，或在 Unity 选择「FuFramework → 服务器 → 打开管理后台」以设置密码。'
      : '请由部署人员使用服务器私有目录中的首次设置链接完成初始化。';
    card(mode, '等待管理员初始化', text, button('已完成设置，重新检查', 'retryLogin', 'refresh', 'btn primary'));
    return;
  }
  const intro = production ? '第 1 步，共 2 步。请设置独立密码，系统会拦截常见或已泄露的密码。下一步绑定验证器。'
    : local ? '首次使用，请在 10 分钟内设置密码。以后仍可从桌面或 Unity 一键进入。'
      : '请为团队测试环境设置管理员密码。之后可在系统管理中添加团队成员。';
  card(mode, '设置管理员密码', intro, `<form data-act="setup">
    ${input('name', '管理员账号', `value="${esc(options.name)}" autocomplete="username" readonly`)}
    ${passwordFields(options.passwordMin)}
    ${submit(production ? '下一步，绑定验证器' : '设置密码并进入工作台')}
    <small>密码长度为 ${esc(options.passwordMin)} 至 128 位，不能全为空白或与账号相同</small>
  </form>`);
  document.querySelector('[name=password]').focus();
}

export function setupCode(mode, key) {
  card(mode, '绑定验证器', '第 2 步，共 2 步。在验证器中添加基于时间的账号，手动录入下方密钥。', `<form data-act="setup">
    <p class="otp-key">${esc(key)}</p>${code}
    ${submit('验证并进入工作台')}<small>请勿分享密钥，验证通过后才会保存管理员凭证</small>
  </form>`);
  document.querySelector('[name=code]').focus();
}

export function changeRequired(me) {
  card(me.mode, '请更换登录密码', '当前密码过于常见或已泄露，原有会话已失效。设置独立的新密码后，请重新登录。', `<form data-act="changeAccount" data-val="password">
    ${input('name', '账号', `value="${esc(me.name)}" autocomplete="username" readonly`)}
    ${input('current', '当前密码', 'required type="password" autocomplete="current-password" maxlength="128"')}
    ${passwordFields(me.passwordMin)}
    ${submit('修改密码并退出')}
    ${button('退出登录', 'logout')}
  </form>`);
}

export function unavailable() {
  card(null, '暂时无法连接后台', '无法确认当前环境，请检查服务状态后重试。', button('重试', 'retryLogin', 'refresh', 'btn primary'));
}
