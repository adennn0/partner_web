import type { Language } from './i18n';

export const authEmailCopy: Record<Language, { resend: string; resent: string; resendFailed: string }> = {
  en: {
    resend: 'Resend confirmation email',
    resent: 'If the address needs confirmation, a new email has been sent.',
    resendFailed: 'We could not send a confirmation email. Try again shortly.',
  },
  tr: {
    resend: 'Doğrulama e-postasını yeniden gönder',
    resent: 'Adres doğrulama bekliyorsa yeni bir e-posta gönderildi.',
    resendFailed: 'Doğrulama e-postası gönderilemedi. Biraz sonra tekrar dene.',
  },
};
