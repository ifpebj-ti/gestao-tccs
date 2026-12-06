import { useState } from 'react';
import { SubmitHandler, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { VerifyTccCodeSchemaType, verifyTccCodeSchema } from '@/app/schemas/verifyTccCodeSchema';
import { toast } from 'react-toastify';
import { env } from 'next-runtime-env';
import Cookies from 'js-cookie';
import { useRouter } from 'next/navigation';

export function useVerifyTccCode() {
  const API_URL = env('NEXT_PUBLIC_API_URL');
  const [isSendingCode, setIsSendingCode] = useState(false);
  const { push } = useRouter();

  const form = useForm<VerifyTccCodeSchemaType>({
    resolver: zodResolver(verifyTccCodeSchema),
    defaultValues: {
      userEmail: '',
      code: ''
    }
  });

  const sendCode = async (email: string): Promise<boolean> => {
    if (!email || !email.trim()) {
      toast.error('Por favor, informe seu e-mail institucional.');
      return false;
    }

    const trimmedEmail = email.trim().toLowerCase();
    if (!trimmedEmail.endsWith('@ifpe.edu.br') && !trimmedEmail.endsWith('.ifpe.edu.br')) {
      toast.error('O e-mail deve ser institucional do IFPE (docente ou discente).');
      return false;
    }

    setIsSendingCode(true);
    try {
      const response = await fetch(`${API_URL}/Tcc/code/send`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({ userEmail: trimmedEmail })
      });

      if (response.ok) {
        toast.success('Código de acesso enviado com sucesso para seu e-mail!');
        return true;
      } else {
        let msg = 'Erro ao enviar código de acesso.';
        try {
          const err = await response.json();
          if (err.message) msg = err.message;
          else if (err.detail) msg = err.detail;
          else if (err.title) msg = err.title;
        } catch { }
        toast.error(msg);
        return false;
      }
    } catch {
      toast.error('Erro de conexão com o servidor. Tente novamente mais tarde.');
      return false;
    } finally {
      setIsSendingCode(false);
    }
  };

  const submitForm: SubmitHandler<VerifyTccCodeSchemaType> = async (data) => {
    try {
      const response = await fetch(`${API_URL}/Tcc/code/verify`, {
        method: 'POST',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({
          userEmail: data.userEmail.trim(),
          code: data.code.trim().toUpperCase()
        })
      });

      if (response.ok) {
        // Armazena temporariamente para evitar redigitação no cadastro e senha
        if (typeof window !== 'undefined') {
          sessionStorage.setItem('first_access_email', data.userEmail.trim());
          sessionStorage.setItem('first_access_code', data.code.trim().toUpperCase());
        }

        // Define cookie temporário para permitir acesso às rotas /autoRegister e /newPassword protegidas pelo middleware
        const isHttps = typeof window !== 'undefined' && window.location.protocol === 'https:';
        Cookies.set('access_token_temp', `verified_${encodeURIComponent(data.userEmail.trim())}`, {
          expires: 15 / (24 * 60), // 15 minutos
          path: '/',
          sameSite: 'lax',
          secure: isHttps
        });

        toast.success('Código de acesso verificado com sucesso!');

        if (window.location.pathname === '/firstAccess') {
          push('/autoRegister');
        } else if (window.location.pathname === '/forgotPassword') {
          push('/newPassword');
        }
      } else {
        let errorMessage = 'Código de acesso inválido ou expirado. Tente novamente.';
        try {
          const errorData = await response.json();
          if (errorData.message) errorMessage = errorData.message;
          else if (errorData.detail) errorMessage = errorData.detail;
          else if (errorData.errors?.Code?.[0]) errorMessage = errorData.errors.Code[0];
          else if (errorData.errors?.UserEmail?.[0]) errorMessage = errorData.errors.UserEmail[0];
        } catch { }
        toast.error(errorMessage);
      }
    } catch {
      toast.error('Erro de conexão ao verificar o código. Tente novamente mais tarde.');
    }
  };

  return { form, submitForm, sendCode, isSendingCode, isSubmitting: form.formState.isSubmitting };
}

