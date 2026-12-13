import type { FlowPactApi } from './contracts';
import { HttpFlowPactApi } from './http-api';
import { MockFlowPactApi } from './mock-api';

const apiMode = import.meta.env.VITE_API_MODE ?? 'mock';
const apiBaseUrl = import.meta.env.VITE_API_BASE_URL ?? window.location.origin;

export const flowPactApi: FlowPactApi =
  apiMode === 'http' ? new HttpFlowPactApi(apiBaseUrl) : new MockFlowPactApi();

export const isMockApi = apiMode !== 'http';
