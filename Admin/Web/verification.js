import { esc, kv, input } from './ui.js';
import { icon } from './art.js';

export const labels = {
  'account.verify': '操作二次验证',
  'account.requireChange': '要求更换风险密码',
  'account.setup': '初始化管理员',
  'account.create': '新建账号',
  'account.edit': '变更角色或状态',
  'account.reset': '重置密码',
  'account.password': '修改本人密码',
  'account.renew': '分配验证器',
  'account.begin': '申请绑定验证器',
  'account.bind': '确认绑定验证器',
  'account.revoke': '强制下线',
  create: '新建环境',
  start: '启动',
  stop: '停止',
  restart: '重启',
  deploy: '重新部署',
  hotfix: '代码热更',
  config: '配置热更',
  configRollback: '回滚配置',
  fetch: '拉取分支',
  prepare: '生成配置',
  build: 'Git 构建',
  rollback: '回滚',
  share: '后台授权',
  maintenance: '维护设置',
  kick: '踢下线',
  player: '角色操作',
};

function summary(path, data, operator) {
  const [area, id, op] = path.split('/');
  const action = area === 'security' ? 'account.' + id : area === 'source' ? id : op || 'create';
  const target = area === 'security' ? data.name || data.id || operator :
    area === 'source' ? data.env || data.ref || 'Git 仓库' : id || data.name;
  return kv('本次操作', action === 'player' ? '修改角色' : labels[action] || action) +
    kv('操作目标', target) + (data.roleId ? kv('角色编号', data.roleId) : '') +
    (data.operationId ? kv('工单号', data.operationId) : '') +
    (data.version && !data.roleId ? kv('版本', data.version) : '') +
    (data.commit ? kv('提交', data.commit) : '');
}

// 保留原表单，只确认已序列化的这一次提交，退出或超时会同时销毁验证码输入框。
export function verifyAction(path, payload, operator, signal) {
  const panel = document.createElement('dialog');
  panel.className = 'verification';
  panel.setAttribute('aria-labelledby', 'verifyTitle');
  panel.innerHTML = `<form>
    <div class="row bar">${icon('shield')}<h2 id="verifyTitle">操作二次验证</h2></div>
    ${summary(path, JSON.parse(payload), operator)}
    <p class="muted">请使用 ${esc(operator)} 的验证器。每个动态码仅可使用一次，刚登录或操作过请等待下一组。</p>
    ${input('verification', '动态验证码', 'required inputmode="numeric" autocomplete="one-time-code" maxlength="6" pattern="[0-9]{6}" placeholder="输入新的 6 位动态码"')}
    <div class="row end"><button type="button" class="btn">取消</button><button type="submit" class="btn primary">验证并执行</button></div>
  </form>`;
  document.body.append(panel);
  const form = panel.querySelector('form');
  return new Promise((resolve, reject) => {
    const cancel = () => panel.close();
    signal.addEventListener('abort', cancel, { once: true });
    panel.onclose = () => {
      signal.removeEventListener('abort', cancel);
      panel.remove();
      reject(new DOMException('已取消二次验证，本次操作未执行。', 'AbortError'));
    };
    form.onsubmit = event => {
      event.preventDefault();
      event.stopPropagation();
      resolve(form.elements.verification.value);
      form.reset();
      panel.close();
    };
    form.querySelector('[type=button]').onclick = cancel;
    panel.showModal();
    form.elements.verification.focus();
    if (signal.aborted) cancel();
  });
}
