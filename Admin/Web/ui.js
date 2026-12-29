import { icon } from './art.js';

const $ = (id) => document.getElementById(id);
const dialog = $('panel');
const esc = (value) =>
  String(value ?? '').replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c],
  );
function button(label, action, ico = '', className = 'btn', value = '') {
  return `<button type="button" data-act="${esc(action)}" data-val="${esc(value)}" class="${className}" aria-label="${esc(label)}" title="${esc(label)}">${icon(ico)}${className.includes('icon-only') ? '' : esc(label)}</button>`;
}
const input = (name, label, attr = '') => `<label>${esc(label)}<input name="${name}" ${attr}></label>`;
const option = (value, text, selected = false) =>
  `<option value="${esc(value)}"${selected ? ' selected' : ''}>${esc(text)}</option>`;
const kv = (key, value) =>
  `<div class="row split detail"><span class="muted">${esc(key)}</span><strong>${esc(value)}</strong></div>`;
const empty = (text) => `<p class="empty">${esc(text)}</p>`;
const frame = (title, sub, cta = '') =>
  `<div class="row split title"><div><h1>${esc(title)}</h1><p class="muted">${esc(sub)}</p></div><div class="row">${cta}</div></div>`;
function formatTime(time) {
  return time ? new Date(time).toLocaleString('zh-CN', { hour12: false }) : '—';
}
function close() {
  dialog.commit = null;
  dialog.close();
  dialog.replaceChildren();
}
function show(title, html, submit = '', drawer = true) {
  dialog.commit = null;
  dialog.className = drawer ? 'drawer' : '';
  dialog.innerHTML = `<div class="split row bar"><h2 id="caption">${esc(title)}</h2>${button('关闭窗口', 'close', 'x', 'icon-only')}</div>${html}<div id="dialogError" role="alert"></div><div class="row end">${button(submit ? '取消' : '关闭', 'close')}${submit}</div>`;
  if (!dialog.open) dialog.showModal();
  dialog.scrollTop = 0;
}
let timer;
function toast(text) {
  clearTimeout(timer);
  $('toast').textContent = text;
  $('toast').hidden = false;
  timer = setTimeout(() => ($('toast').hidden = true), 4200);
}
function error(cause) {
  const message = cause.message || '操作失败，请检查服务连接。';
  if (dialog.open) $('dialogError').textContent = message;
  else $('error').textContent = message;
}
// 单个窗口一次只提交一个任务，避免多次点击造成重复执行。
let busy = false;
async function run(callback) {
  if (busy) return;
  busy = true;
  $('toast').hidden = true;
  document.body.classList.add('waiting');
  $('error').textContent = '';
  if ($('dialogError')) $('dialogError').textContent = '';
  try {
    await callback();
  } catch (e) {
    error(e);
  } finally {
    busy = false;
    document.body.classList.remove('waiting');
  }
}
dialog.addEventListener('cancel', (e) => {
  if (busy) e.preventDefault();
});
dialog.addEventListener('close', () => {
  if (!dialog.open) {
    dialog.commit = null;
    dialog.replaceChildren();
  }
});

export { $, esc, button, input, option, kv, frame, show, close, empty, toast, dialog, formatTime, run };
