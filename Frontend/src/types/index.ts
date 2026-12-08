export interface OneBotConfig {
  url: string;
  token: string;
  selfId: string;
}

export interface BridgeInstanceConfig {
  serverId: number;
  enabled: boolean;
  selfName: string;
  queQiaoUrl: string;
  groupId: string;
  commandPrefix: string;
  adminQq: string[];
  commandWhitelist: string[];
  commandBlacklist: string[];
  syncGameChatToGroup: boolean;
  syncGroupChatToGame: boolean;
  syncPlayerJoinQuit: boolean;
  syncPlayerDeath: boolean;
  syncPlayerAdvancement: boolean;
  gameToGroupFormat: string;
  groupToGameFormat: string;
  listCommandKeyword: string;
}

export interface BridgeStatus {
  oneBotConnected: boolean;
  oneBotUrl: string;
  serverConnected: Record<string, boolean>;
}
