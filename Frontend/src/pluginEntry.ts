import BridgeSettings from './views/BridgeSettings.vue';
import './style.css';
import { ChatIcon } from 'tdesign-icons-vue-next';

export const pluginConfig = {
  name: 'MSLX.Plugin.QqBridge',
  version: '0.1.0',

  routes: [],

  extensions: [
    {
      slot: 'instance-settings-tab',
      component: BridgeSettings,
      label: '群服互通',
      icon: ChatIcon,
    },
  ],
};
