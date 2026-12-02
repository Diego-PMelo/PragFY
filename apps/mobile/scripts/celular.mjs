/**
 * Abre o app no celular pelo Expo Go, sem build: `npm run celular`.
 *
 * - O celular carrega o código direto do PC pelo Tailscale (funciona fora de casa também).
 * - O app fala com a API do PC no endereço do Tailscale (a mesma do APK), não com a de desenvolvimento.
 * - Salvou um arquivo, o celular atualiza na hora.
 *
 * No Expo Go do Android não há push remoto; o resto do app funciona igual.
 * Para apontar para outra API: EXPO_PUBLIC_API_URL=https://... npm run celular
 */
import { execFileSync, spawn } from 'node:child_process';
import { existsSync } from 'node:fs';
import { join } from 'node:path';

function acharTailscale() {
  const noWindows = join(process.env.ProgramFiles ?? 'C:\\Program Files', 'Tailscale', 'tailscale.exe');
  return process.platform === 'win32' && existsSync(noWindows) ? noWindows : 'tailscale';
}

function sair(mensagem) {
  console.error(`\n${mensagem}\n`);
  process.exit(1);
}

const tailscale = acharTailscale();
let status;
try {
  status = JSON.parse(execFileSync(tailscale, ['status', '--json'], { encoding: 'utf8' }));
} catch {
  sair('Não achei o Tailscale. Instale e entre na conta: https://tailscale.com/download');
}
if (status.BackendState !== 'Running') sair('O Tailscale está desconectado. Abra o Tailscale, conecte e rode de novo.');

const ip = (status.Self?.TailscaleIPs ?? []).find((endereco) => endereco.includes('.'));
const nome = status.Self?.DNSName?.replace(/\.$/, '');
if (!ip || !nome) sair('O Tailscale não informou o IP ou o nome deste PC.');

const api = process.env.EXPO_PUBLIC_API_URL ?? `https://${nome}`;
console.log(`\nApp no Expo Go → código em ${ip}:8081 · API em ${api}`);
console.log('No celular: Tailscale ligado, abra o Expo Go e leia o QR code abaixo.\n');

// Uma linha só (sem lista de argumentos): com shell, o Node não escapa argumentos e avisa
const expo = spawn('npx expo start --go', {
  stdio: 'inherit',
  shell: true,
  env: { ...process.env, REACT_NATIVE_PACKAGER_HOSTNAME: ip, EXPO_PUBLIC_API_URL: api },
});
expo.on('exit', (codigo) => process.exit(codigo ?? 0));
