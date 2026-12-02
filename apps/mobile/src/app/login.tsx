import { zodResolver } from '@hookform/resolvers/zod';
import { router } from 'expo-router';
import { useState } from 'react';
import { Controller, useForm } from 'react-hook-form';
import { Text } from 'react-native';
import { z } from 'zod';

import { api } from '@/api/client';
import { useConfig } from '@/api/consultas';
import { Aviso, Botao, Campo, Tela, Titulo } from '@/componentes/ui';
import { useSessao } from '@/sessao/sessao';
import { useCores } from '@/tema/cores';
import { fonte } from '@/tema/tipografia';

const esquema = z.object({
  email: z.email('Informe um e-mail válido.'),
  senha: z.string().min(1, 'Informe a senha.'),
});
type Form = z.infer<typeof esquema>;

export default function Login() {
  const cores = useCores();
  const entrar = useSessao((s) => s.entrar);
  const config = useConfig();
  const [erro, setErro] = useState<string | null>(null);
  const { control, handleSubmit, formState } = useForm<Form>({
    resolver: zodResolver(esquema),
    defaultValues: { email: '', senha: '' },
  });

  const enviar = handleSubmit(async ({ email, senha }) => {
    setErro(null);
    const { data, response } = await api.POST('/api/auth/login', { body: { email, password: senha } });
    if (!response.ok || !data) {
      setErro(response.status === 401 ? 'E-mail ou senha incorretos.' : `Não foi possível entrar (${response.status}).`);
      return;
    }
    await entrar(data);
    router.replace('/');
  });

  const podeCriar = config.data?.funcionalidades.cadastroAberto || config.data?.precisaCriarConta;

  return (
    <Tela>
      <Text style={{ fontSize: 36, letterSpacing: -0.8, ...fonte('800'), color: cores.texto, marginTop: 32 }}>
        Prag<Text style={{ color: cores.destaque }}>Fy</Text>
      </Text>
      <Titulo sub="Entre para ver como está o seu mês.">Bem-vindo de volta</Titulo>

      <Controller
        control={control}
        name="email"
        render={({ field }) => (
          <Campo
            rotulo="E-mail"
            value={field.value}
            onChangeText={field.onChange}
            onBlur={field.onBlur}
            autoCapitalize="none"
            autoComplete="email"
            keyboardType="email-address"
            erro={formState.errors.email?.message}
          />
        )}
      />
      <Controller
        control={control}
        name="senha"
        render={({ field }) => (
          <Campo
            rotulo="Senha"
            value={field.value}
            onChangeText={field.onChange}
            onBlur={field.onBlur}
            secureTextEntry
            autoComplete="current-password"
            onSubmitEditing={() => enviar()}
            erro={formState.errors.senha?.message}
          />
        )}
      />

      {erro ? <Aviso>{erro}</Aviso> : null}
      <Botao titulo="Entrar" onPress={enviar} carregando={formState.isSubmitting} />
      {podeCriar ? <Botao titulo="Criar conta" tipo="secundario" onPress={() => router.replace('/criar-conta')} /> : null}
    </Tela>
  );
}
