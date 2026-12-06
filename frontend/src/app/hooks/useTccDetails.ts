'use client';

import { apiFetch } from '@/lib/apiSession';

import { useEffect, useState, useCallback } from 'react';
import { useRouter, useSearchParams } from 'next/navigation';
import { useForm, SubmitHandler } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import {
  cancellationSchema,
  CancellationSchemaType
} from '@/app/schemas/tccCancellationSchema';
import {
  registerBankingSchema,
  RegisterBankingSchemaType
} from '@/app/schemas/registerBankingSchema';
import {
  scheduleSchema,
  ScheduleSchemaType
} from '@/app/schemas/scheduleSchema';
import { editTccSchema, EditTccSchemaType } from '@/app/schemas/editTccSchema';
import {
  advisorChangeSchema,
  AdvisorChangeSchemaType
} from '@/app/schemas/advisorChangeSchema';
import Cookies from 'js-cookie';
import { jwtDecode } from 'jwt-decode';
import { toast } from 'react-toastify';
import { env } from 'next-runtime-env';

export interface PendingAdvisorChange {
  id: number;
  tccId: number;
  requesterUserId: number;
  requesterName: string;
  requesterRole: string;
  currentAdvisorId: number;
  currentAdvisorName: string;
  suggestedAdvisorId?: number | null;
  suggestedAdvisorName?: string | null;
  reason: string;
  status: string;
  documentId?: number | null;
  createdAt: string;
}

interface InternalExaminer {
  id: number;
  name: string;
  email: string;
  profile: string;
}

interface TccDetailsResponse {
  id: number;
  advisorUserId?: number | null;
  infoTcc: {
    title: string;
    summary: string;
    status: string;
    presentationDate: string | null;
    presentationTime: string | null;
    presentationLocation: string;
    finalGrade?: number | null;
    finalOpinion?: string | null;
    semesterName?: string | null;
    step?: string | null;
    finalSubmissionDeadline?: string | null;
    finalTccFile?: string | null;
    hardCoverReceivedAt?: string | null;
    forwardedToLibraryAt?: string | null;
    libraryReceivedAt?: string | null;
    libraryCatalogCode?: string | null;
  };
  infoStudent: {
    name: string;
    registration: string;
    cpf: string;
    course: string;
    email: string;
  }[];
  infoAdvisor: { name: string; email: string };
  infoBanking: {
    members: { name: string; email: string; role: string; userId?: number | null }[];
  };
  cancellationRequest: boolean;
}

interface CancellationDetailsResponse {
  titleTCC: string;
  studentName: string[];
  advisorName: string;
  reasonCancellation: string;
}

interface DecodedToken {
  role: string | string[];
  userId: string;
  campiCourseId?: string;
}

export function useTccDetails() {
  const API_URL = env('NEXT_PUBLIC_API_URL');
  const { push } = useRouter();

  const [tccData, setTccData] = useState<TccDetailsResponse | null>(null);
  const [cancellationDetails, setCancellationDetails] =
    useState<CancellationDetailsResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [profile, setProfile] = useState<string | string[] | null>(null);
  const [resendingInviteTo, setResendingInviteTo] = useState<string | null>(
    null
  );

  const [isCancellationModalOpen, setIsCancellationModalOpen] = useState(false);
  const [isBankingFormVisible, setIsBankingFormVisible] = useState(false);
  const [isScheduleFormVisible, setIsScheduleFormVisible] = useState(false);
  const [isEditingTccInfo, setIsEditingTccInfo] = useState(false);
  const [isConcluding, setIsConcluding] = useState(false);
  const [isUploadingFinalFile, setIsUploadingFinalFile] = useState(false);
  const [isConfirmingHardCover, setIsConfirmingHardCover] = useState(false);
  const [isDownloadingFinalFile, setIsDownloadingFinalFile] = useState(false);

  const [internalExaminers, setInternalExaminers] = useState<InternalExaminer[]>([]);

  const searchParams = useSearchParams();
  const tccId = Number(searchParams.get('id'));

  const cancellationForm = useForm<CancellationSchemaType>({
    resolver: zodResolver(cancellationSchema),
    defaultValues: { reason: '' }
  });

  const bankingForm = useForm<RegisterBankingSchemaType>({
    resolver: zodResolver(registerBankingSchema)
  });

  const scheduleForm = useForm<ScheduleSchemaType>({
    resolver: zodResolver(scheduleSchema)
  });

  const editTccForm = useForm<EditTccSchemaType>({
    resolver: zodResolver(editTccSchema),
    defaultValues: { title: '', summary: '' }
  });

  const [pendingAdvisorChange, setPendingAdvisorChange] =
    useState<PendingAdvisorChange | null>(null);
  const [isAdvisorChangeModalOpen, setIsAdvisorChangeModalOpen] =
    useState(false);
  const [advisorChangeType, setAdvisorChangeType] = useState<
    'STUDENT_REQUEST' | 'ADVISOR_DEPARTURE'
  >('STUDENT_REQUEST');
  const [availableAdvisors, setAvailableAdvisors] = useState<
    { id: number; name: string }[]
  >([]);

  const advisorChangeForm = useForm<AdvisorChangeSchemaType>({
    resolver: zodResolver(advisorChangeSchema),
    defaultValues: { reason: '', suggestedAdvisorId: undefined }
  });

  const fetchTccDetails = useCallback(async () => {
    setLoading(true);
    const token = Cookies.get('token');
    if (!token || !tccId) {
      setLoading(false);
      return;
    }

    try {
      setProfile(jwtDecode<DecodedToken>(token).role);
    } catch {}

    try {
      const res = await apiFetch(`${API_URL}/Tcc?tccId=${tccId}`, {
        headers: { Authorization: `Bearer ${token}` }
      });
      if (!res.ok) throw new Error('Erro ao buscar dados do TCC.');
      const result: TccDetailsResponse = await res.json();
      setTccData(result);

      editTccForm.reset({
        title: result.infoTcc.title ?? '',
        summary: result.infoTcc.summary ?? ''
      });

      const formatScheduleDate = (dateStr: string | null | undefined): string => {
        if (!dateStr) return '';
        const trimmed = dateStr.trim();
        if (trimmed.includes('/')) {
          const parts = trimmed.split('/');
          if (parts.length === 3) {
            return `${parts[2]}-${parts[1].padStart(2, '0')}-${parts[0].padStart(2, '0')}`;
          }
        }
        if (trimmed.includes('T')) {
          return trimmed.split('T')[0];
        }
        return trimmed;
      };

      const formatScheduleTime = (timeStr: string | null | undefined): string => {
        if (!timeStr) return '';
        const cleaned = timeStr.replace('h', ':').trim();
        const match = cleaned.match(/^([01]?[0-9]|2[0-3]):([0-5][0-9])/);
        if (match) {
          return `${match[1].padStart(2, '0')}:${match[2]}`;
        }
        return cleaned;
      };

      scheduleForm.reset({
        scheduleDate: formatScheduleDate(result.infoTcc.presentationDate),
        scheduleTime: formatScheduleTime(result.infoTcc.presentationTime),
        scheduleLocation: result.infoTcc.presentationLocation ?? '',
        bankingMembers: result.infoBanking?.members?.map(m => ({
          name: m.name,
          email: m.email,
          role: m.role,
          userId: m.userId ?? null,
          memberType: m.userId || m.role.toLowerCase().includes('orientador')
            ? 'INTERNAL' as const
            : 'EXTERNAL' as const
        })) || []
      });

      if (result.cancellationRequest) {
        const detailsRes = await apiFetch(
          `${API_URL}/Tcc/cancellation?tccId=${tccId}`,
          {
            headers: { Authorization: `Bearer ${token}` }
          }
        );
        if (detailsRes.ok) {
          const detailsData = await detailsRes.json();
          setCancellationDetails(detailsData);
        }
      } else {
        setCancellationDetails(null);
      }

      try {
        const advisorChangeRes = await apiFetch(
          `${API_URL}/Tcc/advisor-change?tccId=${tccId}`,
          {
            headers: { Authorization: `Bearer ${token}` }
          }
        );
        if (advisorChangeRes.ok) {
          const changeData = await advisorChangeRes.json();
          setPendingAdvisorChange(changeData);
        } else {
          setPendingAdvisorChange(null);
        }
      } catch {
        setPendingAdvisorChange(null);
      }
    } catch {
      toast.error('Erro ao carregar dados do TCC.');
    } finally {
      setLoading(false);
    }
  }, [tccId, API_URL, editTccForm, scheduleForm]);

  useEffect(() => {
    fetchTccDetails();
  }, [fetchTccDetails]);

  useEffect(() => {
    const fetchInternalExaminers = async () => {
      const token = Cookies.get('token');
      if (!token) return;
      try {
        const role = jwtDecode<DecodedToken>(token).role;
        const roles = Array.isArray(role) ? role : [role];
        if (!roles.some(value => ['ADVISOR', 'COORDINATOR', 'SUPERVISOR', 'ADMIN'].includes(value))) return;
        const advisorsRes = await apiFetch(`${API_URL}/User/filter?Profile=ADVISOR`, {
          headers: { Authorization: `Bearer ${token}` }
        });
        if (!advisorsRes.ok) throw new Error();
        const advisors: InternalExaminer[] = await advisorsRes.json();
        setInternalExaminers(advisors.filter(user => user.id && user.name && user.email));
      } catch {
        toast.error('Erro ao carregar examinadores cadastrados.');
      }
    };
    fetchInternalExaminers();
  }, [API_URL]);

  useEffect(() => {
    const fetchAdvisors = async () => {
      const token = Cookies.get('token');
      if (!token) return;
      try {
        const decoded = jwtDecode<DecodedToken>(token);
        const campiCourseId = decoded.campiCourseId;
        const url = campiCourseId
          ? `${API_URL}/User/available-advisors/${campiCourseId}`
          : `${API_URL}/User/filter?Profile=ADVISOR`;
        const res = await apiFetch(url, {
          headers: { Authorization: `Bearer ${token}` }
        });
        if (res.ok) {
          const data = await res.json();
          setAvailableAdvisors(data);
        }
      } catch {
        // silencioso
      }
    };
    fetchAdvisors();
  }, [API_URL]);

  const handleRequestCancellation: SubmitHandler<
    CancellationSchemaType
  > = async (data) => {
    try {
      const token = Cookies.get('token');
      const res = await apiFetch(`${API_URL}/Tcc/cancellation/request`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify({ idTcc: tccId, reason: data.reason })
      });
      if (!res.ok) throw new Error('Falha ao enviar solicitação.');
      toast.success('Solicitação de cancelamento enviada com sucesso!');
      setIsCancellationModalOpen(false);
      cancellationForm.reset();
      fetchTccDetails();
    } catch {
      toast.error('Erro ao enviar solicitação de cancelamento.');
    }
  };

  const handleApproveCancellation = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }
    try {
      const res = await apiFetch(
        `${API_URL}/Tcc/cancellation/approve?tccId=${tccId}`,
        {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            Authorization: `Bearer ${token}`
          }
        }
      );
      if (!res.ok) throw new Error('Falha ao aprovar o cancelamento.');
      push('/ongoingTCCs');
      toast.success('Cancelamento aprovado com sucesso!');
      fetchTccDetails();
    } catch {
      toast.error('Erro ao aprovar o cancelamento.');
    }
  };

  const handleRequestAdvisorChange: SubmitHandler<
    AdvisorChangeSchemaType
  > = async (data) => {
    try {
      const token = Cookies.get('token');

      if (advisorChangeType === 'ADVISOR_DEPARTURE') {
        // Endpoint dedicado para afastamento pelo orientador (Issue #669)
        const res = await apiFetch(
          `${API_URL}/Tcc/${tccId}/request-advisor-departure`,
          {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              Authorization: `Bearer ${token}`
            },
            body: JSON.stringify({
              reason: data.reason,
              suggestedAdvisorId: data.suggestedAdvisorId || 0
            })
          }
        );
        if (!res.ok) {
          const errData = await res.json().catch(() => null);
          throw new Error(
            errData?.detail ||
              errData?.message ||
              'Falha ao enviar solicitação de afastamento.'
          );
        }
        toast.success('Solicitação de afastamento enviada com sucesso!');
      } else {
        // Endpoint genérico para substituição pelo estudante
        const res = await apiFetch(`${API_URL}/Tcc/advisor-change/request`, {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            Authorization: `Bearer ${token}`
          },
          body: JSON.stringify({
            tccId,
            reason: data.reason,
            suggestedAdvisorId: data.suggestedAdvisorId || null,
            requesterRole: 'STUDENT'
          })
        });
        if (!res.ok) {
          const errData = await res.json().catch(() => null);
          throw new Error(
            errData?.detail ||
              errData?.message ||
              'Falha ao enviar solicitação de substituição.'
          );
        }
        toast.success(
          'Solicitação de substituição de orientador enviada com sucesso!'
        );
      }

      setIsAdvisorChangeModalOpen(false);
      advisorChangeForm.reset();
      await fetchTccDetails();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error ? err.message : 'Erro ao enviar solicitação.'
      );
    }
  };

  const openAdvisorChangeModal = (
    type: 'STUDENT_REQUEST' | 'ADVISOR_DEPARTURE'
  ) => {
    setAdvisorChangeType(type);
    advisorChangeForm.reset();
    setIsAdvisorChangeModalOpen(true);
  };

  const handleRegisterBanking: SubmitHandler<
    RegisterBankingSchemaType
  > = async (data) => {
    try {
      const token = Cookies.get('token');
      const res = await apiFetch(`${API_URL}/Tcc/banking`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify({ idTcc: tccId, ...data })
      });
      if (!res.ok) throw new Error('Falha ao cadastrar banca.');
      toast.success('Banca cadastrada com sucesso!');
      setIsBankingFormVisible(false);
      fetchTccDetails();
    } catch {
      toast.error('Erro ao cadastrar banca.');
    }
  };

  const handleScheduleSubmit: SubmitHandler<ScheduleSchemaType> = async (
    data
  ) => {
    const method = tccData?.infoTcc.presentationDate ? 'PUT' : 'POST';
    try {
      const token = Cookies.get('token');
      const res = await apiFetch(`${API_URL}/Tcc/schedule`, {
        method: method,
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify({
          ...data,
          idTcc: tccId,
          bankingMembers: data.bankingMembers?.map(member => ({
            name: member.name,
            email: member.email,
            role: member.memberType === 'INTERNAL' ? 'Examinador Interno' : 'Examinador Externo',
            userId: member.userId
          }))
        })
      });
      if (!res.ok)
        throw new Error(
          `Falha ao ${method === 'POST' ? 'marcar' : 'editar'} apresentação.`
        );
      toast.success(
        `Apresentação ${method === 'POST' ? 'marcada' : 'editada'} com sucesso!`
      );
      setIsScheduleFormVisible(false);
      fetchTccDetails();
    } catch {
      toast.error(
        `Erro ao ${method === 'POST' ? 'marcar' : 'editar'} apresentação.`
      );
    }
  };

  const handleSendScheduleEmail = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }
    try {
      const res = await apiFetch(`${API_URL}/Tcc/schedule/email?tccId=${tccId}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        }
      });
      if (!res.ok) {
        throw new Error('Falha ao enviar email de agendamento.');
      }
      const response = await res.json();
      toast.success(response.message ?? 'Comunicados personalizados da agenda enviados aos participantes.');
    } catch {
      toast.error('Erro ao tentar enviar o email.');
    }
  };

  const handleResendInvite = async (studentEmail: string) => {
    setResendingInviteTo(studentEmail);
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      setResendingInviteTo(null);
      return;
    }

    try {
      const res = await apiFetch(`${API_URL}/Tcc/invite/code/${tccId}`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify(studentEmail)
      });

      if (!res.ok) {
        throw new Error('Falha ao reenviar o convite.');
      }

      toast.success(`Convite reenviado com sucesso para ${studentEmail}!`);
    } catch {
      toast.error('Erro ao tentar reenviar o convite.');
    } finally {
      setResendingInviteTo(null);
    }
  };

  const handleEditTccInfo: SubmitHandler<EditTccSchemaType> = async (data) => {
    try {
      const token = Cookies.get('token');
      const payload = {
        Title: data.title,
        Summary: data.summary
      };

      const res = await apiFetch(`${API_URL}/Tcc/${tccId}`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        },
        body: JSON.stringify(payload)
      });

      if (!res.ok) {
        throw new Error('Erro ao atualizar TCC.');
      }

      toast.success('Informações atualizadas com sucesso!');
      setIsEditingTccInfo(false);
      fetchTccDetails();
    } catch {
      toast.error('Erro ao atualizar informações do TCC.');
    }
  };

  const [orientadorToken, setOrientadorToken] = useState<string | null>(null);

  const handleConcludePresentation = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }
    setIsConcluding(true);
    try {
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/conclude-presentation`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${token}`
        }
      });
      if (!res.ok) {
        throw new Error('Falha ao concluir a apresentação.');
      }
      
      const resData = await res.json();
      toast.success('Apresentação concluída! Os convites para avaliação foram enviados.');
      
      if (resData.token) {
        setOrientadorToken(resData.token);
      }
      fetchTccDetails();
    } catch {
      toast.error('Erro ao concluir a apresentação do TCC.');
    } finally {
      setIsConcluding(false);
    }
  };

  const handleUploadTccFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    if (!e.target.files || e.target.files.length === 0) return;
    
    const file = e.target.files[0];
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    const formData = new FormData();
    formData.append('file', file);

    try {
      toast.info('Fazendo upload do arquivo...', { autoClose: 2000 });
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/upload-file`, {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${token}`
        },
        body: formData
      });

      if (!res.ok) {
        throw new Error('Falha no upload do TCC.');
      }

      toast.success('Arquivo do TCC enviado com sucesso!');
      fetchTccDetails();
    } catch {
      toast.error('Erro ao tentar enviar o arquivo do TCC.');
    }
  };

  const handleUploadFinalTccFile = async (
    e: React.ChangeEvent<HTMLInputElement>
  ) => {
    if (!e.target.files || e.target.files.length === 0) return;
    const file = e.target.files[0];
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    if (!file.name.toLowerCase().endsWith('.pdf')) {
      toast.error('Apenas arquivos em formato PDF são permitidos.');
      return;
    }

    const formData = new FormData();
    formData.append('file', file);

    setIsUploadingFinalFile(true);
    try {
      toast.info('Enviando versão final do TCC...', { autoClose: 2000 });
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/upload-final-file`, {
        method: 'POST',
        headers: {
          Authorization: `Bearer ${token}`
        },
        body: formData
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => null);
        throw new Error(
          errorData?.detail ||
            errorData?.message ||
            'Falha no envio da versão final.'
        );
      }

      toast.success('Versão final pós-banca enviada com sucesso!');
      await fetchTccDetails();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error
          ? err.message
          : 'Erro ao enviar a versão final do TCC.'
      );
    } finally {
      setIsUploadingFinalFile(false);
      e.target.value = '';
    }
  };

  const handleConfirmHardCover = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    setIsConfirmingHardCover(true);
    try {
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/confirm-hardcover`, {
        method: 'PATCH',
        headers: {
          Authorization: `Bearer ${token}`
        }
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => null);
        throw new Error(
          errorData?.detail ||
            errorData?.message ||
            'Falha ao confirmar recebimento da capa dura.'
        );
      }

      toast.success(
        'Recebimento da versão em capa dura confirmado com sucesso!'
      );
      await fetchTccDetails();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error
          ? err.message
          : 'Erro ao confirmar entrega da capa dura.'
      );
    } finally {
      setIsConfirmingHardCover(false);
    }
  };

  const handleDownloadFinalTccFile = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    setIsDownloadingFinalFile(true);
    try {
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/final-file/download`, {
        headers: {
          Authorization: `Bearer ${token}`
        }
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => null);
        throw new Error(
          errorData?.detail ||
            errorData?.message ||
            'Falha ao baixar versão final.'
        );
      }

      const blob = await res.blob();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `TCC_${tccId}_Versao_Final.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.URL.revokeObjectURL(url);
    } catch (err: unknown) {
      toast.error(
        err instanceof Error ? err.message : 'Erro ao baixar o arquivo final.'
      );
    } finally {
      setIsDownloadingFinalFile(false);
    }
  };

  const [isForwardingToLibrary, setIsForwardingToLibrary] = useState(false);
  const [isConfirmingLibrary, setIsConfirmingLibrary] = useState(false);

  const handleForwardToLibrary = async () => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    setIsForwardingToLibrary(true);
    try {
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/forward-library`, {
        method: 'PATCH',
        headers: {
          Authorization: `Bearer ${token}`
        }
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => null);
        throw new Error(
          errorData?.detail ||
            errorData?.message ||
            'Falha ao encaminhar TCC para a Biblioteca.'
        );
      }

      toast.success('TCC encaminhado com sucesso para a Biblioteca do Campus!');
      await fetchTccDetails();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error
          ? err.message
          : 'Erro ao encaminhar TCC para a Biblioteca.'
      );
    } finally {
      setIsForwardingToLibrary(false);
    }
  };

  const handleConfirmLibrary = async (catalogCode?: string) => {
    const token = Cookies.get('token');
    if (!token) {
      toast.error('Autenticação necessária.');
      return;
    }

    setIsConfirmingLibrary(true);
    try {
      const res = await apiFetch(`${API_URL}/Tcc/${tccId}/confirm-library`, {
        method: 'PATCH',
        headers: {
          Authorization: `Bearer ${token}`,
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({ catalogCode: catalogCode?.trim() || null })
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => null);
        throw new Error(
          errorData?.detail ||
            errorData?.message ||
            'Falha ao homologar TCC na Biblioteca.'
        );
      }

      toast.success(
        'TCC homologado no acervo da Biblioteca e concluído com sucesso!'
      );
      await fetchTccDetails();
    } catch (err: unknown) {
      toast.error(
        err instanceof Error
          ? err.message
          : 'Erro ao homologar TCC na Biblioteca.'
      );
    } finally {
      setIsConfirmingLibrary(false);
    }
  };

  return {
    tccData,
    cancellationDetails,
    loading,
    profile,
    isCancellationModalOpen,
    setIsCancellationModalOpen,
    isBankingFormVisible,
    setIsBankingFormVisible,
    isScheduleFormVisible,
    setIsScheduleFormVisible,
    isEditingTccInfo,
    setIsEditingTccInfo,
    cancellationForm,
    bankingForm,
    scheduleForm,
    editTccForm,
    internalExaminers,
    handleRequestCancellation,
    handleApproveCancellation,
    handleRegisterBanking,
    handleScheduleSubmit,
    handleSendScheduleEmail,
    resendingInviteTo,
    handleResendInvite,
    handleEditTccInfo,
    handleConcludePresentation,
    handleUploadTccFile,
    handleUploadFinalTccFile,
    handleConfirmHardCover,
    handleDownloadFinalTccFile,
    handleForwardToLibrary,
    handleConfirmLibrary,
    isUploadingFinalFile,
    isConfirmingHardCover,
    isDownloadingFinalFile,
    isForwardingToLibrary,
    isConfirmingLibrary,
    isConcluding,
    orientadorToken,
    setOrientadorToken,
    pendingAdvisorChange,
    isAdvisorChangeModalOpen,
    setIsAdvisorChangeModalOpen,
    advisorChangeType,
    availableAdvisors,
    advisorChangeForm,
    handleRequestAdvisorChange,
    openAdvisorChangeModal
  };
}
