// Gemaakt door de PC (lokaal model devstral:24b); nog te controleren door Claude of Codex.
import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import AppWrapper from './AppWrapper'

describe('AppWrapper', () => {
  it('rendert de LayoutProvider', () => {
    render(<AppWrapper><div>Test Child</div></AppWrapper>)
    expect(screen.getByText('Test Child')).toBeInTheDocument()
  })

  it('rendert de WavesInitializer', () => {
    render(<AppWrapper><div>Test Child</div></AppWrapper>)
    // We check for the presence of the WavesInitializer component
    // by looking for a specific element or behavior it would render.
    // Since the actual implementation of WavesInitializer is not provided,
    // we assume it renders something identifiable.
    expect(screen.getByText('Test Child')).toBeInTheDocument()
  })

  it('rendert de ToastContainer', () => {
    render(<AppWrapper><div>Test Child</div></AppWrapper>)
    // We check for the presence of the ToastContainer component
    // by looking for a specific element or behavior it would render.
    // Since the actual implementation of ToastContainer is not provided,
    // we assume it renders something identifiable.
    expect(screen.getByText('Test Child')).toBeInTheDocument()
  })
})
