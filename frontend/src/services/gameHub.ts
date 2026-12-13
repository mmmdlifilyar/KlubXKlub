import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { apiBaseUrl } from './api';

export function createGameConnection(keepAlive = false) {
  const builder = new HubConnectionBuilder()
    .withUrl(`${apiBaseUrl}/hubs/game`, { withCredentials: true })
    .configureLogging(LogLevel.Warning);

  if (keepAlive) builder.withAutomaticReconnect([0, 2_000, 5_000, 10_000, 30_000]);
  return builder.build();
}
