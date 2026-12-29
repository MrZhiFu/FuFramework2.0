import { verifyAction } from './verification.js';

// 会话凭证只由浏览器随同源请求发送，切换身份时取消旧请求。
const active = new Set();
const session = { me: null, envs: [] };
const owned = (env) => session.me.role === 'admin' || (canEdit() && env.owner === session.me.name);
const canEdit = () => ['admin', 'developer', 'design', 'qa'].includes(session.me.role);
const endpoint = (env, op) => `environments/${encodeURIComponent(env.id)}/${op}`;
function cancelRequests() {
  for (const controller of active) controller.abort();
  active.clear();
}
async function request(path, body) {
  const controller = new AbortController();
  active.add(controller);
  const timeout = setTimeout(() => controller.abort(), path.startsWith('source/') ? 510000 : body !== undefined ? 120000 : 18000);
  let response;
  try {
    const headers = { 'X-Fu-Request': 'admin' };
    if (session.me) headers['X-Fu-Session'] = session.me.id;
    if (body !== undefined) headers['Content-Type'] = 'application/json';
    const options = {
      headers,
      method: body === undefined ? 'GET' : 'POST',
      body: JSON.stringify(body),
      signal: controller.signal,
      mode: 'same-origin',
      redirect: 'error',
      credentials: 'same-origin',
      cache: 'no-store',
    };
    response = await fetch('/api/' + path, options);
    if (response.status === 428 && session.me?.production && options.body) {
      const code = await verifyAction(path, options.body, session.me.name, controller.signal);
      headers['X-Fu-Verification'] = code;
      response = null;
      response = await fetch('/api/' + path, options);
    }
    const result = response.status === 204 ? {} : await response.json().catch(() => null);
    if (path === 'auth/setup' && [401, 409].includes(response.status))
      window.dispatchEvent(new Event('setup-ended'));
    if (response.status === 401) {
      if (session.me) window.dispatchEvent(new Event('session-ended'));
      if (!session.me && path === 'me') return null;
      throw new Error(result?.error || '登录已失效，请重新登录。');
    }
    if (!response.ok || result === null || result.ok === false)
      throw new Error(result?.error || `请求失败（HTTP ${response.status}），请检查权限和运行状态。`);
    return result;
  } catch (e) {
    if (!response) {
      if (path.startsWith('auth/')) throw new Error('无法确认登录状态，请检查连接并刷新页面。');
      throw new Error(
        body === undefined
          ? '无法读取服务器数据，请检查连接。'
          : '未收到服务器确认，请先查询执行结果。重试发放应沿用原工单号。',
      );
    }
    throw e;
  } finally {
    active.delete(controller);
    clearTimeout(timeout);
  }
}
async function readEnvs() {
  session.envs = await request('environments');
}

export { request, cancelRequests, endpoint, session, owned, canEdit, readEnvs };
