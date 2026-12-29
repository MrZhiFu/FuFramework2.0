import { session, request, cancelRequests, readEnvs } from './api.js';
import { brand, icon } from './art.js';
import { $, esc, button, option, show, close, empty, dialog, run } from './ui.js';
import { listPage, buildsPage, envActions, renderTable, title } from './env.js';
import { home, monitor, audit, auditActions } from './overview.js';
import { playerPage, playerActions, validId, resetPlayer, query } from './player.js';
import { environment, loginPage, promptCode, setupPage, setupCode, changeRequired, unavailable } from './login.js';
import { security, securityActions, roles } from './security.js';

const pages = {
  security: ['系统管理', 'shield'],
  home: ['工作台', 'grid'],
  envs: ['研发环境', 'box'],
  builds: ['构建发布', 'send'],
  monitor: ['服务监控', 'pulse'],
  player: ['玩家编辑器', 'user'],
  audit: ['操作审计', 'history'],
};
const entryLink = /^#(launch|setup)=(.*)$/;
let mode;
const systemTheme = matchMedia('(prefers-color-scheme: dark)');
const prefs = { theme: 'light', color: 'violet', density: 'normal' };
try {
  for (const key in prefs) prefs[key] = localStorage.getItem('fu.' + key) || prefs[key];
} catch {}
function applyTheme() {
  const night = prefs.theme === 'dark' || (prefs.theme === 'system' && systemTheme.matches);
  document.body.classList.toggle('night', night);
  document.body.classList.toggle('compact', prefs.density === 'compact');
  document.body.dataset.color = prefs.color;
  if ($('theme')) $('theme').innerHTML = button('切换明暗', 'toggle', night ? 'sun' : 'moon', 'icon-only');
  repaint();
}
function appearance() {
  const choices = {
    theme: ['明暗模式', { light: '浅色', dark: '深色', system: '跟随系统' }],
    color: ['强调色', { violet: '紫藤', blue: '海蓝', teal: '松石' }],
    density: ['列表行高', { normal: '常规 · 63 px', compact: '紧凑 · 47 px' }],
  };
  show(
    '外观设置',
    Object.entries(choices)
      .map(
        ([key, [name, options]]) =>
          `<label>${name}<select data-pref="${key}">${Object.entries(options)
            .map(([id, label]) => option(id, label, prefs[key] === id))
            .join('')}</select></label>`,
      )
      .join(''),
  );
}
function setPref(key, value) {
  prefs[key] = value;
  try {
    localStorage.setItem('fu.' + key, value);
  } catch {}
  applyTheme();
}
function clearSession() {
  Object.assign(session, {
    me: null,
    section: null,
    accounts: [],
    player: null,
    target: '',
    envs: [],
    history: [],
    stars: new Set(),
    page: '',
    tabs: new Set(['home']),
    filters: { query: '', owner: '', status: '' },
  });
}
function reset() {
  cancelRequests();
  close();
  $('toast').hidden = true;
  clearSession();
  loginPage(mode);
}
async function enter(me) {
  session.me = me;
  mode = me.mode;
  if (me.mustChange) return changeRequired(me);
  shell();
  await page('home');
}
async function login(_, form) {
  const data = Object.fromEntries(new FormData(form));
  data.remember = !!data.remember;
  const result = await request('auth/login', data);
  if (result.challenge) return promptCode();
  await enter(result);
}
async function setup(_, form) {
  const { password, confirm, code } = Object.fromEntries(new FormData(form));
  if (password !== confirm) throw new Error('两次密码输入不一致，请重新确认。');
  const result = await request('auth/setup', code === undefined ? { password } : { code });
  if (result.key) return setupCode(mode, result.key);
  await enter(result);
}
async function restore() {
  const fragment = entryLink.exec(location.hash);
  if (fragment) history.replaceState(null, '', location.pathname);
  let options;
  try {
    options = await request('auth/options');
    mode = options.mode;
    if (fragment) {
      const path = fragment[1] === 'launch' ? 'auth/local' : 'auth/initialize';
      const result = await request(path, { ticket: fragment[2] });
      if (result.needsSetup) return setupPage(mode, result);
      return enter(result);
    }
    if (options.needsSetup) return setupPage(mode, options);
    const me = await request('me');
    if (me) return enter(me);
    reset();
  } catch (e) {
    if (!options) unavailable();
    else if (options.needsSetup) setupPage(mode, options);
    else reset();
    throw e;
  }
}
async function checkSession() {
  if (!session.me || document.hidden || document.body.classList.contains('waiting')) return;
  // 临时网络中断保留页面，明确失效时由请求层统一退出。
  await request('me').catch(() => {});
}
function shell() {
  const { name, role } = session.me;
  const account = `<span class="avatar">${esc(Array.from(name)[0])}</span><div class="identity"><strong>${esc(name)}</strong><small>${esc(roles[role])}</small></div>`;
  const nav = (id) => button(pages[id][0], 'page', pages[id][1], 'nav', id);
  $('app').innerHTML =
    `<aside>${brand}<div class="project row">${icon('cube')}${environment(mode)}</div>
 <nav><small>概览</small>${nav('home')}<small>研发与运维</small>${nav('envs')}${nav('builds')}${nav('monitor')}<small>游戏管理</small>${nav('player')}${nav('audit')}${nav('security')}</nav>
 <div class="grow"></div>${button('外观设置', 'appearance', 'paint', 'nav')}<div class="row profile">${account}${button('退出', 'logout', 'next', 'icon-only')}</div></aside>
 <div class="workspace"><header class="row nowrap">${button('切换侧栏', 'collapse', 'panel', 'icon-only')}<span class="crumb">FuFramework ${icon('right')}</span><strong id="pageName"></strong><div class="grow"></div>
 <button class="finder" data-act="search" aria-label="全局搜索">${icon('search')}<span>搜索环境、玩家或页面</span><kbd>Ctrl K</kbd></button>
 <span id="theme"></span>${button('刷新数据', 'refresh', 'refresh', 'icon-only')}${button('退出登录', 'logout', 'next', 'icon-only')}</header><div id="tabs" class="row"></div><main id="view"></main></div>`;
  applyTheme();
}
function navigation() {
  $('pageName').textContent = pages[session.page][0];
  document
    .querySelectorAll('aside .nav')
    .forEach((el) => el.classList.toggle('selected', el.dataset.val === session.page));
  $('tabs').innerHTML =
    session.tabs.size === 1
      ? ''
      : Array.from(
          session.tabs,
          (id) =>
            `<div class="${id === session.page ? 'selected' : ''}">${button(pages[id][0], 'page', '', 'link', id)}${id === 'home' ? '' : button('关闭' + pages[id][0], 'drop', 'x', 'icon-only', id)}</div>`,
        ).join('');
}
function repaint() {
  if (session.page === 'home' && $('view')) $('view').innerHTML = home();
}
async function page(id, target = '', role = '') {
  close();
  if (matchMedia('(max-width:970px)').matches) document.body.classList.remove('fold');
  session.page = id;
  session.tabs.add(id);
  navigation();
  const view = $('view');
  view.innerHTML = empty('读取中…');
  try {
    await readEnvs();
    if (id === 'home') session.history = await request('audit');
    const render = { home, security, envs: listPage, builds: buildsPage, monitor, audit, player: () => playerPage(target, role) };
    view.innerHTML = await render[id]();
    if (id === 'envs') renderTable();
  } catch (e) {
    view.innerHTML = `<div class="card">${empty('读取失败，请检查服务状态和权限。')}${button('重试', 'refresh', 'refresh')}</div>`;
    throw e;
  }
}
function search() {
  show(
    '全局搜索',
    '<label class="search">' +
      icon('search') +
      '<input id="find" placeholder="页面、环境名称、编号或角色 ID" aria-label="关键词"></label><div id="matches"></div>',
    '',
    false,
  );
  $('find').focus();
  matches();
}
function matches() {
  const q = $('find').value.trim().toLowerCase();
  const output = [];
  if (validId(q)) output.push(button('查询角色 ' + q, 'locate', 'user', 'nav', q));
  for (const [id, [label, ico]] of Object.entries(pages))
    if (label.includes(q)) output.push(button(label, 'page', ico, 'nav', id));
  for (const env of session.envs)
    if (title(env).toLowerCase().includes(q)) output.push(button(title(env), 'detail', 'box', 'nav', env.id));
  $('matches').innerHTML = output.join('') || empty('没有匹配的页面或环境。');
}
function refresh() {
  return page(session.page, session.target);
}
Object.assign(session, { refresh, repaint });
const handlers = {
  ...envActions,
  ...playerActions,
  ...auditActions,
  ...securityActions,
  login,
  setup,
  retryLogin: restore,
  logout: async () => {
    await request('auth/logout', {});
    reset();
  },
  close,
  refresh,
  search,
  appearance,
  page: (id) => page(id),
  player: (id) => page('player', id),
  locate: async (role) => {
    await page('player', session.target, role);
    if ($('role') && session.target) await query();
  },
  failures: () => {
    session.filters = { query: '', owner: '', status: 'failed' };
    return page('envs');
  },
  density: () => setPref('density', prefs.density === 'normal' ? 'compact' : 'normal'),
  toggle: () => setPref('theme', document.body.classList.contains('night') ? 'light' : 'dark'),
  collapse: () => document.body.classList.toggle('fold'),
  drop: (id) => {
    session.tabs.delete(id);
    if (id === session.page) return page('home');
    navigation();
  },
};
function dispatch(el) {
  return run(() => handlers[el.dataset.act](el.dataset.val ?? '', el));
}
// 抽屉和页面通过同一入口提交操作，使键盘回车与点击走同一套防重逻辑。
document.addEventListener('click', (event) => {
  const el = event.target.closest('button[data-act]');
  if (el) dispatch(el);
});
document.addEventListener('submit', (event) => {
  event.preventDefault();
  dispatch(event.target);
});
document.addEventListener('input', ({ target }) => {
  if (target.id === 'find') matches();
  if (['query', 'owner', 'status'].includes(target.id)) renderTable();
  if (['role', 'target'].includes(target.id)) resetPlayer();
  if (target.dataset.pref) setPref(target.dataset.pref, target.value);
  if (target.id === 'selectAll')
    document.querySelectorAll('[name=selected]').forEach((el) => (el.checked = target.checked));
  if (target.name === 'selected') $('selectAll').checked = !document.querySelector('[name=selected]:not(:checked)');
});
document.addEventListener('keydown', (event) => {
  if (session.me && !dialog.open && event.ctrlKey && event.key.toLowerCase() === 'k') {
    event.preventDefault();
    run(search);
  }
});
window.addEventListener('session-ended', reset);
window.addEventListener('setup-ended', () => setupPage(mode, { canSetup: false }));
// 浏览器可能把启动链接交给已打开的同一标签页，此时仅触发片段变化。
window.addEventListener('hashchange', () => {
  if (entryLink.test(location.hash)) location.reload();
});
window.addEventListener('pageshow', (e) => {
  if (e.persisted) location.reload();
});
document.addEventListener('visibilitychange', checkSession);
setInterval(checkSession, 30000);
systemTheme.addEventListener('change', applyTheme);
clearSession();
applyTheme();
run(restore);
