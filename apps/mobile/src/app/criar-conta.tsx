import { zodResolver } from '@hookform/resolvers/zod';
import { useQueryClient } from '@tanstack/react-query';
import { router } from 'expo-router';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';

import { api, detalheDoProblema, errosDeValidacao } from '@/api/client';
import { chaves, useConfig } from '@/api/consultas';
import { Aviso, Botao, Campo, Tela, Titulo } from '@/componentes/ui';
import { useSessao } from '@/sessao/sessao';

const esquema = z
  .object({
    nome: z.string().trim().min(1, 'Como podemos te chamar?').max(120, 'Use no máximo 120 caracteres.'),
    email: z.email('Informe um e-mail válido.'),
    senha: z.string().min(10, 'Use pelo menos 10 caracteres.'),
    confirmacao: z.string(),
  })
  .refine((f) => f.senha === f.confirmacao, { path: ['confirmacao'], message: 'As senhas não são iguais.' });
type Form = z.infer<typeof esquema>;

export default function CriarConta() {
  const config = useConfig();
  const entrar = useSessao((s) => s.entrar);
  const queryClient = useQueryClient();
  const [erro, setErro] = useState<string | null>(null);
  const [tokenConfiguracao, setTokenConfiguracao] = useState('');
  const { control, handleSubmit, formState } = useForm<Form>({
    resolver: zodResolver(esquema),
    defaultValues: { nome: '', email: '', senha: '', confirmacao: '' },
  });

  const primeiroAcesso = config.data?.precisaCriarConta && !config.data.funcionalidades.cadastroAberto;
  const precisaToken = !!config.data?.precisaTokenConfiguracao;

  const enviar = handleSubmit(async ({ nome, email, senha }) => {
    setErro(null);
    if (precisaToken && !tokenConfiguracao.trim()) {
      setErro('Informe o código de configuração que apareceu ao rodar o configurar.ps1 no computador.');
      return;
    }
    const cadastro = await api.POST('/api/auth/register', {
      body: { email, password: senha },
      headers: precisaToken ? { 'X-Token-Configuracao': tokenConfiguracao.trim() } : undefined,
    });
    if (!cadastro.response.ok) {
      if (cadastro.response.status === 403) {
        setErro(
          precisaToken
            ? (detalheDoProblema(cadastro.error) ?? 'Código de configuração inválido.')
            : 'O cadastro está fechado nesta edição. Entre com a conta já criada.',
        );
      } else {
        const erros = Object.values(errosDeValidacao(cadastro.error)).flat();
        setErro(erros.length ? erros.join(' ') : `Não foi possível criar a conta (${cadastro.response.status}).`);
      }
      return;
    }

    const login = await api.POST('/api/auth/login', { body: { email, password: senha } });
    if (!login.data) {
      router.replace('/login');
      return;
    }
    await entrar(login.data);
    await api.PUT('/api/eu', { body: { nome } });
    await queryClient.invalidateQueries({ queryKey: chaves.config });
    // Na Pessoal, o segundo passo são as credenciais do Meu Pluggy da conta (o dono pode já usar as do servidor)
    router.replace(config.data?.funcionalidades.conexaoPorWidget ? '/' : '/meu-pluggy?cadastro=1');
  });

  return (
    <Tela>
      <Titulo
        sub={
          primeiroAcesso
            ? 'Primeiro acesso: esta será a conta do dono do PragFy. Depois dela, o cadastro fecha.'
            : config.data?.funcionalidades.conexaoPorWidget
              ? 'Grátis. Sem cartão, sem pegadinha.'
              : 'Passo 1 de 2. Depois, você cola as credenciais do seu Meu Pluggy.'
        }>
        Crie sua conta
      </Titulo>

      {(['nome', 'email', 'senha', 'confirmacao'] as const).map((campo) => (
        <Controller
          key={campo}
          control={control}
          name={campo}
          render={({ field }) => (
            <Campo
              rotulo={{ nome: 'Nome', email: 'E-mail', senha: 'Senha (mínimo de 10 caracteres)', confirmacao: 'Repita a senha' }[campo]}
              value={field.value}
              onChangeText={field.onChange}
              onBlur={field.onBlur}
              autoCapitalize={campo === 'nome' ? 'words' : 'none'}
              keyboardType={campo === 'email' ? 'email-address' : 'default'}
              secureTextEntry={campo === 'senha' || campo === 'confirmacao'}
              autoComplete={campo === 'email' ? 'email' : campo === 'nome' ? 'name' : 'new-password'}
              erro={formState.errors[campo]?.message}
            />
          )}
        />
      ))}

      {precisaToken ? (
        <Campo
          rotulo="Código de configuração (aparece ao rodar o configurar.ps1)"
          value={tokenConfiguracao}
          onChangeText={setTokenConfiguracao}
          autoCapitalize="none"
          autoCorrect={false}
        />
      ) : null}

      <Aviso tipo="info">O PragFy nunca movimenta seu dinheiro e não indica produtos financeiros.</Aviso>
      {erro ? <Aviso>{erro}</Aviso> : null}
      <Botao titulo="Criar conta" onPress={enviar} carregando={formState.isSubmitting} />
      {!primeiroAcesso ? <Botao titulo="Já tenho conta" tipo="secundario" onPress={() => router.replace('/login')} /> : null}
    </Tela>
  );
}
