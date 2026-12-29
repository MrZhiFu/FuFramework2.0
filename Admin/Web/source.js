import { request, session, endpoint } from './api.js';
import { $, button, option, kv, show, close, toast } from './ui.js';

// 两次点击之间始终使用已展示的完整提交号，分支前移不会改变发布内容。
export async function source(env, refresh = false, program = false) {
  const { refs } = await request(refresh ? 'source/fetch' : 'source/refs', {});
  const saved = program ? env?.programRef : env?.sourceRef;
  const preferred = saved || env?.branch || 'refs/remotes/origin/main';
  const select = refs.map((ref) => option(ref, ref.replace(/^refs\//, ''), ref === preferred)).join('');
  show(
    env && !program ? '配置热更' : 'Git 构建',
    (env ? kv('目标环境', env.id + ' · ' + env.name) + kv(program ? '当前程序版本' : '保留程序版本', env.version) : '') +
      '<p class="muted">选择本地分支、远端跟踪分支或标签。要获取同事刚推送的提交，请先拉取 origin。</p>' +
      '<label>来源<select id="sourceRef">' + select + '</select></label>' +
      '<div class="row tools">' + button('拉取 origin', program ? 'fetchProgram' : 'fetchRefs', 'refresh', 'btn', env?.id || '') + '</div>',
    refs.length ? button('选择提交', 'commit', '', 'btn primary') : '',
  );
  $('panel').commit = () => history(env, $('sourceRef').value, program);
}
async function history(env, ref, program) {
  const config = env && !program;
  const { history } = await request('source/history', { ref });
  const entries = history.map(([sha, date, author, subject]) =>
    option(sha, [sha.slice(0, 10), date, author, subject].join(' · '))).join('');
  show(
    '选择提交',
    kv('来源', ref) + '<label>最近提交<select id="revision">' + entries + '</select></label>' +
      '<label>指定更早的提交（可选）<input id="exact" placeholder="完整 40 位 SHA" maxlength="40"></label>' +
      (config ? '<p class="muted">独立生成双端配置，检查读表结构。确认后才会切换在线数据。</p>' :
        '<p class="warn">将编译该提交的服务器代码并执行测试。请仅选择可信提交。构建完成后可选择目标环境。</p>'),
    button(config ? '生成并预览' : '开始构建', 'commit', '', 'btn primary'),
  );
  $('panel').commit = async () => {
    const commit = ($('exact').value.trim() || $('revision').value).toLowerCase();
    if (!/^[a-f0-9]{40}$/.test(commit)) throw new Error('请指定完整提交号。');
    $('caption').textContent = config ? '正在生成双端配置…' : '正在构建服务器…';
    try {
      if (config) return await preview(env, ref, commit);
      const { version } = await request('source/build', { ref, commit });
      show('构建成功', kv('来源', ref) + kv('提交', commit) + kv('版本', version),
        button('选择环境', 'release', 'send', 'btn primary', version), false);
      if (env) $('panel').querySelector('[data-act=release]').dataset.env = env.id;
    } finally {
      if ($('caption')?.textContent.endsWith('…')) $('caption').textContent = '选择提交';
    }
  };
}
async function preview(env, ref, commit) {
  const data = await request('source/prepare', { env: env.id, ref, commit });
  show(
    '核对配置变更',
    kv('目标', env.id + ' · ' + env.name) + kv('来源', ref) + kv('提交', commit) +
      kv('服务端变更', data.changed.join('、') || '无') + kv('客户端同步', data.client ? '更新共用业务表' : '无变化') +
      '<p class="muted">保持程序版本和在线连接，读取全部表成功后切换。可从环境详情回滚。</p>',
    data.changed.length || data.client ? button('确认配置热更', 'commit', '', 'btn primary') : '',
  );
  $('panel').commit = async () => {
    await request(endpoint(env, 'config'), { id: data.id });
    close();
    toast('配置已生效');
    await session.refresh();
  };
}
