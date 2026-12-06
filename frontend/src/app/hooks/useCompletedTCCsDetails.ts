'use client';

import { apiFetch } from '@/lib/apiSession';

import { useState, useEffect, useCallback } from 'react';
import { useParams } from 'next/navigation';
import Cookies from 'js-cookie';
import { toast } from 'react-toastify';
import { env } from 'next-runtime-env';

interface InfoTcc {
  title: string;
  summary: string;
  status?: string;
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
}
interface InfoStudent { name: string; registration: string; cpf: string; course: string; email: string; }
interface InfoAdvisor { name: string; email: string; }
interface InfoBanking { members: { name: string; email: string; role: string }[]; }

export interface CompletedTccDetailsResponse {
  infoTcc: InfoTcc;
  infoStudent: InfoStudent[];
  infoAdvisor: InfoAdvisor;
  infoBanking: InfoBanking;
}

export function useCompletedTccDetails() {
  const [tccDetails, setTccDetails] = useState<CompletedTccDetailsResponse | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const params = useParams();
  const tccId = params.id as string;
  const API_URL = env('NEXT_PUBLIC_API_URL');

  const fetchDetails = useCallback(async () => {
    if (!tccId) return;
    setIsLoading(true);
    const token = Cookies.get('token');

    try {
      const res = await apiFetch(`${API_URL}/Tcc?tccId=${tccId}`, {
        headers: { Authorization: `Bearer ${token}` },
      });
      if (!res.ok) throw new Error('Falha ao buscar detalhes do TCC.');
      const data = await res.json();
      setTccDetails(data);
    } catch {
      toast.error('Erro ao carregar detalhes do TCC.');
    } finally {
      setIsLoading(false);
    }
  }, [tccId, API_URL]);

  useEffect(() => {
    fetchDetails();
  }, [fetchDetails]);

  return { tccDetails, isLoading };
}