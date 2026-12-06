import { useEffect, useRef, type RefObject } from 'react'

const FOCUSBAAR = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'

export function useDialoogFocus(ref: RefObject<HTMLElement | null>, sluiten: () => void) {
  const sluitRef = useRef(sluiten)
  useEffect(() => { sluitRef.current = sluiten }, [sluiten])
  useEffect(() => {
    const dialoog = ref.current
    if (!dialoog) return
    const vorig = document.activeElement instanceof HTMLElement ? document.activeElement : null
    const focusbaar = () => [...dialoog.querySelectorAll<HTMLElement>(FOCUSBAAR)].filter(el => el.getAttribute('aria-hidden') !== 'true')
    ;(focusbaar()[0] ?? dialoog).focus()
    const toets = (event: KeyboardEvent) => {
      if (event.key === 'Escape') { event.preventDefault(); sluitRef.current(); return }
      if (event.key !== 'Tab') return
      const elementen = focusbaar()
      if (!elementen.length) { event.preventDefault(); dialoog.focus(); return }
      const eerste = elementen[0], laatste = elementen.at(-1)!
      if (event.shiftKey && (document.activeElement === eerste || !dialoog.contains(document.activeElement))) {
        event.preventDefault(); laatste.focus()
      } else if (!event.shiftKey && (document.activeElement === laatste || !dialoog.contains(document.activeElement))) {
        event.preventDefault(); eerste.focus()
      }
    }
    dialoog.addEventListener('keydown', toets)
    return () => {
      dialoog.removeEventListener('keydown', toets)
      if (vorig?.isConnected) vorig.focus()
    }
  }, [ref])
}
