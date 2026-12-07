/**
 * Publica a atualização JS da edição Comercial (EAS Update, canal "comercial"): `npm run publicar:comercial`.
 *
 * Roda com APP_VARIANT=comercial, para o app.config.ts montar a variante certa (pacote e esquema do app). As variáveis
 * do ambiente "preview" do EAS (EXPO_PUBLIC_API_URL da API no Azure) entram pelo --environment.
 */
import { spawn } from 'node:child_process';

const filho = spawn('npx', ['--yes', 'eas-cli@latest', 'update', '--channel', 'comercial', '--environment', 'preview', '--auto'], {
  stdio: 'inherit',
  shell: process.platform === 'win32',
  env: { ...process.env, APP_VARIANT: 'comercial' },
});
filho.on('exit', (codigo) => process.exit(codigo ?? 1));
