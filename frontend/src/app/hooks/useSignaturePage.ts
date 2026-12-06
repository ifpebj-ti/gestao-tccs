'use client';

import { apiFetch } from '@/lib/apiSession';

import { useState, useEffect, useCallback, useRef } from 'react';
import { useParams, useRouter, useSearchParams } from 'next/navigation';
import { toast } from 'react-toastify';
import Cookies from 'js-cookie';
import { jwtDecode } from 'jwt-decode';
import { env } from 'next-runtime-env';

interface DecodedToken {
  userId: string;
  role: string | string[];
}

export function useSignaturePage() {
  const { push } = useRouter();
  const [documentUrl, setDocumentUrl] = useState<string | null>(null);
  const [documentHtml, setDocumentHtml] = useState<string | null>(null);
  const [documentName, setDocumentName] = useState<string>('');
  const [isLoading, setIsLoading] = useState(true);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [tccFile, setTccFile] = useState<File | null>(null);
  const [signatureSuccess, setSignatureSuccess] = useState<{
    isOpen: boolean;
    isDefenseDocument: boolean;
    tccId: string | null;
  } | null>(null);
  const iframeRef = useRef<HTMLIFrameElement>(null);
  const issuedDocument = useRef<{ key: string; proof: string } | null>(null);

  const params = useParams();
  const searchParams = useSearchParams();

  const documentId = params.documentId as string;
  const tccId = searchParams.get('tccId');
  const docNameFromParams = searchParams.get('docName');
  const studentId = searchParams.get('studentId');

  const API_URL = env('NEXT_PUBLIC_API_URL');

  const fetchDocument = useCallback(async () => {
    if (!documentId || !tccId) return;

    setIsLoading(true);
    const token = Cookies.get('token');
    try {
      const res = await apiFetch(
        `${API_URL}/Signature/document?tccId=${tccId}&documentId=${documentId}&studentId=${studentId == "null" ? 0 : studentId}`,
        {
          headers: { Authorization: `Bearer ${token}` }
        }
      );
      if (!res.ok)
        throw new Error('Documento não encontrado ou link expirado.');

      const data = await res.json();
      if (data.isHtml) {
        setDocumentHtml(data.url);
        setDocumentUrl(null);
      } else {
        setDocumentUrl('data:application/pdf;base64,' + data.url);
        setDocumentHtml(null);
      }

      if (data.url) {
        const path = data.url.split('?')[0];
        const filenameEncoded = path.substring(path.lastIndexOf('/') + 1);
        const filenameDecoded = decodeURIComponent(filenameEncoded);
        setDocumentName(filenameDecoded);
      }
    } catch {
      toast.error('Erro ao carregar o documento. O link pode ter expirado.');
    } finally {
      setIsLoading(false);
    }
  }, [documentId, tccId, studentId, API_URL]);

  useEffect(() => {
    fetchDocument();
  }, [fetchDocument]);

  const handleDownloadDocument = async (scheduleData?: { date: string, time: string, location: string }) => {
    const token = Cookies.get('token');
    if (!tccId || !documentId || !token) {
      toast.error('Informações insuficientes para realizar o download.');
      return false;
    }

    try {

      let res: Response;
      if (documentHtml) {
        const doc = iframeRef.current?.contentDocument;
        const fields = Array.from(doc?.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input, textarea') ?? [],
          field => field.tagName === 'INPUT' && ['checkbox', 'radio'].includes(field.type)
            ? String((field as HTMLInputElement).checked)
            : field.value);
        const localSchedule = scheduleData ?? (doc ? {
          date: doc.querySelector<HTMLInputElement>('input[name="data_defesa"]')?.value,
          time: doc.querySelector<HTMLInputElement>('input[name="hora_defesa"]')?.value,
          location: doc.querySelector<HTMLInputElement>('input[name="local_defesa"]')?.value
        } : undefined);

        res = await apiFetch(`${API_URL}/Signature/document/download/html`, {
          method: 'POST',
          headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
          body: JSON.stringify({
            tccId: Number(tccId),
            documentId: Number(documentId),
            studentId,
            fields,
            scheduleDate: localSchedule?.date || undefined,
            scheduleTime: localSchedule?.time || undefined,
            scheduleLocation: localSchedule?.location || undefined
          })
        });
      } else {
        res = await apiFetch(
          `${API_URL}/Signature/document/download?tccId=${tccId}&documentId=${documentId}&studentId=${studentId}`,
          { headers: { Authorization: `Bearer ${token}` } }
        );
      }
      if (!res.ok) throw new Error('Erro ao baixar o documento.');
      const proof = res.headers.get('X-Gradus-Document-Proof');
      if (!proof) throw new Error('O servidor não emitiu o PDF oficial.');
      issuedDocument.current = { key: `${tccId}/${documentId}`, proof };

      let filename = docNameFromParams || documentName;

      if (!filename) {
        const contentDisposition = res.headers.get('Content-Disposition');
        if (contentDisposition) {
          const filenameMatch =
            contentDisposition.match(/filename="?([^"]+)"?/);
          if (filenameMatch && filenameMatch[1]) {
            filename = decodeURIComponent(filenameMatch[1]);
          }
        }
      }

      if (!filename) {
        filename = 'documento.pdf';
      }

      if (filename.toLowerCase().endsWith('.html')) {
        filename = filename.substring(0, filename.length - 5) + '.pdf';
      } else if (!filename.toLowerCase().endsWith('.pdf')) {
        filename += '.pdf';
      }

      const blob = await res.blob();
      const url = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = url;

      link.setAttribute('download', filename);

      document.body.appendChild(link);
      link.click();
      link.parentNode?.removeChild(link);
      window.URL.revokeObjectURL(url);
      return true;
    } catch {
      toast.error('Não foi possível baixar o documento.');
      return false;
    }
  };

  const handleSignDocument = async () => {
    if (!selectedFile) {
      toast.warn('Por favor, selecione um arquivo para assinar.');
      return;
    }
    if (issuedDocument.current?.key !== `${tccId}/${documentId}`) {
      toast.error('Baixe o PDF oficial nesta tela antes de enviá-lo assinado.');
      return;
    }
    setIsSubmitting(true);
    const token = Cookies.get('token');

    let userId = '';
    try {
      userId = jwtDecode<DecodedToken>(token!).userId;
    } catch {
      toast.error('Erro de autenticação.');
      setIsSubmitting(false);
      return;
    }

    const formData = new FormData();
    formData.append('File', selectedFile);
    formData.append('TccId', tccId!);
    formData.append('DocumentId', documentId);
    formData.append('UserId', userId);
    formData.append('DocumentProof', issuedDocument.current.proof);

    try {
      if (tccFile) {
        const formDataTcc = new FormData();
        formDataTcc.append('file', tccFile);
        
        await apiFetch(`${API_URL}/Tcc/${tccId}/upload-file`, {
          method: 'POST',
          headers: { Authorization: `Bearer ${token}` },
          body: formDataTcc
        });
      }

      const res = await apiFetch(`${API_URL}/Signature`, {
        method: 'POST',
        headers: { Authorization: `Bearer ${token}` },
        body: formData
      });
      if (!res.ok) {
        const error = await res.json().catch(() => null);
        toast.error(error?.detail ?? error?.message ?? 'Erro ao submeter a assinatura.');
        return;
      }
      const isDefesaDoc =
        documentName.toUpperCase().includes('ATA') ||
        documentName.toUpperCase().includes('AVALIATIVA') ||
        documentName.toUpperCase().includes('CONCLUSÃO') ||
        (docNameFromParams && (
          docNameFromParams.toUpperCase().includes('ATA') ||
          docNameFromParams.toUpperCase().includes('AVALIATIVA') ||
          docNameFromParams.toUpperCase().includes('CONCLUSÃO')
        ));

      toast.success('Documento assinado e enviado com sucesso!');

      let bankingDestination: string | null = null;
      if (token) {
        try {
          const decoded = jwtDecode<DecodedToken>(token);
          const roles = Array.isArray(decoded.role) ? decoded.role : [decoded.role];
          if (roles.includes('ADVISOR') && tccId) {
            const tccResponse = await apiFetch(`${API_URL}/Tcc?tccId=${tccId}`, {
              headers: { Authorization: `Bearer ${token}` },
              cache: 'no-store'
            });
            if (tccResponse.ok) {
              const tcc = await tccResponse.json();
              const isPresentationStage =
                tcc.infoTcc?.step === 'PRESENTATION_AND_EVALUATION';
              const isResponsibleAdvisor =
                Number(tcc.advisorUserId) === Number(decoded.userId);
              if (isPresentationStage && isResponsibleAdvisor) {
                bankingDestination = `/banking/manage?id=${tccId}`;
              }
            }
          }
        } catch {
          // Se não for possível confirmar a etapa, mantém o fluxo padrão de assinaturas.
        }
      }

      if (isDefesaDoc) {
        setSignatureSuccess({
          isOpen: true,
          isDefenseDocument: true,
          tccId
        });
      } else if (bankingDestination) {
        push(bankingDestination);
      } else if (documentName.includes("ANEXO VIII") || docNameFromParams?.includes("ANEXO VIII")) {
        push(`/ongoingTCCs/details?id=${tccId}`);
      } else {
        push('/pendingSignatures');
      }
    } catch {
      toast.error('Ocorreu um erro ao submeter sua assinatura.');
    } finally {
      setIsSubmitting(false);
    }
  };

  const isAnexoVIII = documentName.includes("ANEXO VIII") || docNameFromParams?.includes("ANEXO VIII");
  let isAdvisor = false;
  
  if (typeof window !== 'undefined') {
    const token = Cookies.get('token');
    if (token) {
      try {
        const decoded = jwtDecode<DecodedToken>(token);
        const roles = Array.isArray(decoded.role) ? decoded.role : [decoded.role];
        isAdvisor = roles.includes('ADVISOR');
      } catch {}
    }
  }

  return {
    documentId,
    tccId,
    documentUrl,
    documentHtml,
    documentName,
    isLoading,
    isSubmitting,
    selectedFile,
    setSelectedFile,
    tccFile,
    setTccFile,
    handleSignDocument,
    handleDownloadDocument,
    API_URL,
    iframeRef,
    isAnexoVIII,
    isAdvisor,
    signatureSuccess,
    setSignatureSuccess
  };
}
