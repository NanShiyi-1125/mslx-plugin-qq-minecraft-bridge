<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue';
import { MessagePlugin } from 'tdesign-vue-next';
import { InfoCircleIcon, RefreshIcon } from 'tdesign-icons-vue-next';
import {
  getOneBotConfig,
  saveOneBotConfig,
  getInstanceConfig,
  saveInstanceConfig,
  getBridgeStatus,
  sendTestGroupMessage,
} from '../api/bridge';
import type { BridgeInstanceConfig, BridgeStatus } from '../types';

const props = defineProps<{
  serverId?: number;
  instanceId?: number;
}>();

const emits = defineEmits<{
  (e: 'success'): void;
  (e: 'saved'): void;
}>();

const currentServerId = computed(() => props.serverId || props.instanceId || 0);
const nodeContext = (window as any).MSLX_NodeContext?.use?.();
const httpClient = nodeContext?.request;

const loading = ref(false);
const saving = ref(false);
const testing = ref(false);
const status = ref<BridgeStatus | null>(null);

const oneBot = ref({ url: 'ws://127.0.0.1:3001', token: '', selfId: '' });
const oneBotSaving = ref(false);

const formData = ref<BridgeInstanceConfig>({
  serverId: 0,
  enabled: false,
  selfName: '',
  queQiaoUrl: 'ws://127.0.0.1:8080',
  groupId: '',
  commandPrefix: '#',
  adminQq: [],
  commandWhitelist: [],
  commandBlacklist: ['stop', 'restart', 'op', 'deop', 'ban', 'pardon', 'kick', 'whitelist'],
  syncGameChatToGroup: true,
  syncGroupChatToGame: true,
  syncPlayerJoinQuit: true,
  syncPlayerDeath: true,
  syncPlayerAdvancement: false,
  gameToGroupFormat: '[{server}] {player}: {message}',
  groupToGameFormat: '[QQ] {nick}: {message}',
  listCommandKeyword: '在线玩家',
});

const adminQqText = ref('');
const whitelistText = ref('');
const blacklistText = ref('');

const splitLines = (value: string) =>
  value
    .split(/[\n,，;；\s]+/)
    .map((item) => item.trim())
    .filter((item) => item.length > 0);

const loadStatus = async () => {
  try {
    status.value = await getBridgeStatus(httpClient);
  } catch {
    status.value = null;
  }
};

const load = async () => {
  if (!currentServerId.value) return;
  loading.value = true;
  try {
    const [instance, global] = await Promise.all([
      getInstanceConfig(currentServerId.value, httpClient),
      getOneBotConfig(httpClient),
    ]);

    if (instance) {
      formData.value = {
        serverId: currentServerId.value,
        enabled: instance.enabled ?? false,
        selfName: instance.selfName || '',
        queQiaoUrl: instance.queQiaoUrl || 'ws://127.0.0.1:8080',
        groupId: instance.groupId || '',
        commandPrefix: instance.commandPrefix || '#',
        adminQq: instance.adminQq || [],
        commandWhitelist: instance.commandWhitelist || [],
        commandBlacklist: instance.commandBlacklist || [],
        syncGameChatToGroup: instance.syncGameChatToGroup ?? true,
        syncGroupChatToGame: instance.syncGroupChatToGame ?? true,
        syncPlayerJoinQuit: instance.syncPlayerJoinQuit ?? true,
        syncPlayerDeath: instance.syncPlayerDeath ?? true,
        syncPlayerAdvancement: instance.syncPlayerAdvancement ?? false,
        gameToGroupFormat: instance.gameToGroupFormat || '[{server}] {player}: {message}',
        groupToGameFormat: instance.groupToGameFormat || '[QQ] {nick}: {message}',
        listCommandKeyword: instance.listCommandKeyword ?? '在线玩家',
      };

      adminQqText.value = (instance.adminQq || []).join('\n');
      whitelistText.value = (instance.commandWhitelist || []).join('\n');
      blacklistText.value = (instance.commandBlacklist || []).join('\n');
    }

    if (global) {
      oneBot.value = {
        url: global.url || 'ws://127.0.0.1:3001',
        token: global.token || '',
        selfId: global.selfId || '',
      };
    }

    await loadStatus();
  } catch (err: any) {
    MessagePlugin.error(err?.message || '读取群服互通配置失败');
  } finally {
    loading.value = false;
  }
};

watch(() => currentServerId.value, (val) => { if (val) load(); }, { immediate: true });
onMounted(loadStatus);

const handleSave = async () => {
  if (!currentServerId.value) return;

  saving.value = true;
  try {
    await saveInstanceConfig(
      currentServerId.value,
      {
        ...formData.value,
        adminQq: splitLines(adminQqText.value),
        commandWhitelist: splitLines(whitelistText.value),
        commandBlacklist: splitLines(blacklistText.value),
      },
      httpClient
    );
    MessagePlugin.success('群服互通配置已保存，正在重连');
    emits('success');
    emits('saved');
    await loadStatus();
  } catch (err: any) {
    MessagePlugin.error(err?.message || '保存失败');
  } finally {
    saving.value = false;
  }
};

const handleSaveOneBot = async () => {
  oneBotSaving.value = true;
  try {
    await saveOneBotConfig({ ...oneBot.value }, httpClient);
    MessagePlugin.success('OneBot 配置已保存，正在重连');
    await loadStatus();
  } catch (err: any) {
    MessagePlugin.error(err?.message || '保存失败');
  } finally {
    oneBotSaving.value = false;
  }
};

const handleTest = async () => {
  if (!currentServerId.value) return;
  testing.value = true;
  try {
    const msg = await sendTestGroupMessage(currentServerId.value, httpClient);
    MessagePlugin.success(msg);
  } catch (err: any) {
    MessagePlugin.error(err?.message || '发送失败');
  } finally {
    testing.value = false;
  }
};

const serverConnected = computed(() => {
  const map = status.value?.serverConnected || {};
  return map[String(currentServerId.value)] ?? false;
});
</script>

<template>
  <div class="qqbridge-settings flex flex-col mx-auto w-full pb-8 text-xs sm:text-sm text-[var(--td-text-color-primary)]">
    <t-loading :loading="loading">
      <!-- 连接状态 -->
      <div class="mb-5 p-3.5 rounded-xl bg-[var(--td-bg-color-secondarycontainer)] border border-[var(--td-component-border)] flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div class="flex items-center gap-4">
          <div class="flex items-center gap-2">
            <span :class="['w-2 h-2 rounded-full', status?.oneBotConnected ? 'bg-emerald-500' : 'bg-slate-400']"></span>
            <span>OneBot：{{ status?.oneBotConnected ? '已连接' : '未连接' }}</span>
          </div>
          <div class="flex items-center gap-2">
            <span :class="['w-2 h-2 rounded-full', serverConnected ? 'bg-emerald-500' : 'bg-slate-400']"></span>
            <span>鹊桥：{{ serverConnected ? '已连接' : '未连接' }}</span>
          </div>
        </div>
        <div class="flex items-center gap-2">
          <t-button size="small" variant="text" @click="loadStatus">
            <template #icon><refresh-icon /></template>
            刷新状态
          </t-button>
          <t-button size="small" theme="primary" variant="outline" :loading="testing" @click="handleTest">
            发送测试消息
          </t-button>
        </div>
      </div>

      <!-- 全局 OneBot -->
      <div class="flex items-center gap-2 mt-2 mb-4 pb-2 border-b border-dashed border-[var(--td-component-border)]">
        <div class="w-1 h-4 bg-[var(--color-primary)] rounded-full"></div>
        <h2 class="text-base font-bold m-0">OneBot 连接（全局）</h2>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-3 gap-3 p-3">
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">WebSocket 地址</span>
          <t-input v-model="oneBot.url" placeholder="ws://127.0.0.1:3001" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">Access Token（可空）</span>
          <t-input v-model="oneBot.token" type="password" placeholder="留空表示不鉴权" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">机器人 QQ（仅展示）</span>
          <t-input v-model="oneBot.selfId" placeholder="例如 123456789" clearable />
        </div>
      </div>
      <div class="flex justify-end px-3 pb-3">
        <t-button size="small" theme="primary" :loading="oneBotSaving" @click="handleSaveOneBot">保存并重连</t-button>
      </div>

      <!-- 实例配置 -->
      <div class="flex items-center gap-2 mt-6 mb-4 pb-2 border-b border-dashed border-[var(--td-component-border)]">
        <div class="w-1 h-4 bg-[var(--color-primary)] rounded-full"></div>
        <h2 class="text-base font-bold m-0">本实例互通</h2>
      </div>

      <div class="flex items-center justify-between p-3 border-b border-dashed border-[var(--td-component-border)] rounded-xl">
        <div>
          <div class="text-sm font-medium">启用群服互通</div>
          <div class="text-xs text-[var(--td-text-color-secondary)] mt-1">关闭后不再连接本实例的鹊桥，也不再转发消息。</div>
        </div>
        <t-switch v-model="formData.enabled" size="large" />
      </div>

      <div class="grid grid-cols-1 md:grid-cols-2 gap-3 p-3 border-b border-dashed border-[var(--td-component-border)]">
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">鹊桥 WebSocket 地址</span>
          <t-input v-model="formData.queQiaoUrl" placeholder="ws://127.0.0.1:8080" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">服务端名（x-self-name）</span>
          <t-input v-model="formData.selfName" placeholder="留空使用实例名" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">绑定 QQ 群号</span>
          <t-input v-model="formData.groupId" placeholder="例如 123456789" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">命令前缀</span>
          <t-input v-model="formData.commandPrefix" placeholder="#" clearable />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">在线玩家查询关键词</span>
          <t-input v-model="formData.listCommandKeyword" placeholder="例如 在线玩家，留空关闭" clearable />
        </div>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-3 gap-3 p-3 border-b border-dashed border-[var(--td-component-border)]">
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">管理员 QQ（每行一个）</span>
          <t-textarea v-model="adminQqText" :autosize="{ minRows: 3, maxRows: 6 }" placeholder="只有这些 QQ 能在群里执行服务器命令" />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">命令白名单前缀（可空）</span>
          <t-textarea v-model="whitelistText" :autosize="{ minRows: 3, maxRows: 6 }" placeholder="留空表示不限制" />
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">命令黑名单前缀</span>
          <t-textarea v-model="blacklistText" :autosize="{ minRows: 3, maxRows: 6 }" placeholder="默认拦截 stop、op 等高危命令" />
        </div>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-2 gap-3 p-3 border-b border-dashed border-[var(--td-component-border)]">
        <div class="flex items-center justify-between">
          <span class="text-xs">游戏聊天 → 群</span>
          <t-switch v-model="formData.syncGameChatToGroup" />
        </div>
        <div class="flex items-center justify-between">
          <span class="text-xs">群聊天 → 游戏</span>
          <t-switch v-model="formData.syncGroupChatToGame" />
        </div>
        <div class="flex items-center justify-between">
          <span class="text-xs">玩家进出播报</span>
          <t-switch v-model="formData.syncPlayerJoinQuit" />
        </div>
        <div class="flex items-center justify-between">
          <span class="text-xs">死亡播报</span>
          <t-switch v-model="formData.syncPlayerDeath" />
        </div>
        <div class="flex items-center justify-between">
          <span class="text-xs">成就播报</span>
          <t-switch v-model="formData.syncPlayerAdvancement" />
        </div>
      </div>

      <div class="grid grid-cols-1 md:grid-cols-2 gap-3 p-3">
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">游戏 → 群 格式</span>
          <t-input v-model="formData.gameToGroupFormat" placeholder="[{server}] {player}: {message}" clearable />
          <span class="text-[11px] text-[var(--td-text-color-placeholder)]">可用占位符：{server} {player} {message}</span>
        </div>
        <div class="flex flex-col gap-1">
          <span class="text-[11px] text-[var(--td-text-color-secondary)]">群 → 游戏 格式</span>
          <t-input v-model="formData.groupToGameFormat" placeholder="[QQ] {nick}: {message}" clearable />
          <span class="text-[11px] text-[var(--td-text-color-placeholder)]">可用占位符：{nick} {qq} {message}</span>
        </div>
      </div>

      <div class="mt-4 p-3 rounded-xl bg-blue-500/5 border border-blue-500/20 text-xs leading-relaxed flex items-start gap-2 text-[var(--td-text-color-secondary)]">
        <info-circle-icon class="text-blue-500 shrink-0 mt-0.5" />
        <span>
          服务端需安装鹊桥（QueQiao）mod 或插件并开启 WebSocket。群内以命令前缀开头的消息会作为服务器命令下发，仅管理员 QQ 可用，黑名单默认拦截 stop、op 等。
        </span>
      </div>

      <div class="mt-6 pt-4 flex items-center justify-end gap-3 border-t border-[var(--td-component-border)]">
        <t-button theme="default" variant="base" @click="load">重置</t-button>
        <t-button theme="primary" :loading="saving" @click="handleSave">保存设置</t-button>
      </div>
    </t-loading>
  </div>
</template>

<style scoped>
.qqbridge-settings {
  width: 100%;
}
</style>
