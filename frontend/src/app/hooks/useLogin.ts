import { SubmitHandler, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { loginSchema, LoginSchemaType } from '@/app/schemas/loginSchema';
import { toast } from 'react-toastify';
import { apiFetch, storeBrowserSession } from '@/lib/apiSession';
import { useRouter } from 'next/navigation';
import { env } from 'next-runtime-env';

export function useLogin() {
  const API_URL = env('NEXT_PUBLIC_API_URL');
  const { push } = useRouter();
  const form = useForm<LoginSchemaType>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      email: '',
      password: ''
    }
  });

  const submitForm: SubmitHandler<LoginSchemaType> = async (data) => {
    try {
      const response = await apiFetch(`${API_URL}/Auth/session/login`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({
          email: data.email,
          password: data.password
        })
      });

      if (response.ok) {
        const contentType = response.headers.get('content-type');
        if (contentType && contentType.includes('application/json')) {
          const result = await response.json();
          if (typeof result.session !== 'string' || !storeBrowserSession(result.session)) {
            toast.error('Não foi possível iniciar a sessão.');
            return;
          }
          toast.success('Login realizado com sucesso!');
          push('/homePage');
        } else {
          toast.success('Login realizado com sucesso!');
        }
      } else {
        toast.error('Senha ou email incorretos. Tente novamente.');
      }
    } catch {
      toast.error('Erro ao enviar o login. Tente novamente mais tarde.');
    }
  };

  return { form, submitForm, isSubmitting: form.formState.isSubmitting};
}
