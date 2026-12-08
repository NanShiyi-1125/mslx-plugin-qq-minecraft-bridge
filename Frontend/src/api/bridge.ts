import defaultRequest from 'mslx-request';
import type { OneBotConfig, BridgeInstanceConfig, BridgeStatus } from '../types';

export type HttpClient = {
  get: (config: any, options?: any) => Promise<any>;
  post: (config: any, options?: any) => Promise<any>;
};

const BASE_URL = '/api/plugin/mslx-plugin-qq-minecraft-bridge/bridge';

export async function getOneBotConfig(client: HttpClient = defaultRequest): Promise<OneBotConfig> {
  return await client.get({ url: `${BASE_URL}/onebot-config` });
}

export async function saveOneBotConfig(data: Partial<OneBotConfig>, client: HttpClient = defaultRequest): Promise<void> {
  return await client.post({ url: `${BASE_URL}/onebot-config`, data });
}

export async function getInstanceConfig(serverId: number, client: HttpClient = defaultRequest): Promise<BridgeInstanceConfig> {
  return await client.get({ url: `${BASE_URL}/instance-config/${serverId}` });
}

export async function saveInstanceConfig(
  serverId: number,
  data: Partial<BridgeInstanceConfig>,
  client: HttpClient = defaultRequest
): Promise<void> {
  return await client.post({ url: `${BASE_URL}/instance-config/${serverId}`, data });
}

export async function getBridgeStatus(client: HttpClient = defaultRequest): Promise<BridgeStatus> {
  return await client.get({ url: `${BASE_URL}/status` });
}

export async function sendTestGroupMessage(serverId: number, client: HttpClient = defaultRequest): Promise<string> {
  const res: any = await client.post({ url: `${BASE_URL}/test-group/${serverId}` });
  return res?.message || '测试消息已发送';
}
