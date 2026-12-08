import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api/client'
import Steam from './Steam'

const mocks=vi.hoisted(()=>({instellingen:vi.fn(),info:vi.fn()}))
vi.mock('@/api/client',async importOriginal=>{const echt=await importOriginal<typeof import('@/api/client')>();return{...echt,api:{...echt.api,metadataInstellingen:mocks.instellingen,steamInfo:mocks.info}}})

describe('Steam bij een spelspot',()=>{
  beforeEach(()=>vi.clearAllMocks())
  it('toont beoordelingen en laat een appid handmatig corrigeren',async()=>{
    vi.mocked(api.metadataInstellingen).mockResolvedValue({aan:true,taal:'nl-NL',sleutelIngesteld:false,steamSleutelIngesteld:true})
    vi.mocked(api.steamInfo).mockImplementation(async(_id,appid)=>appid?{appId:appid,naam:'Gecorrigeerd spel',score:90,stemmen:50,url:'https://store.steampowered.com/app/42/',screenshots:[]}:{appId:1,naam:'Spel',score:80,stemmen:100,url:'https://store.steampowered.com/app/1/',screenshots:['https://cdn.example/1.jpg']})
    const client=new QueryClient({defaultOptions:{queries:{retry:false}}})
    render(<QueryClientProvider client={client}><Steam id="spot-1" /></QueryClientProvider>)
    expect(await screen.findByText('Spel')).toBeVisible()
    expect(screen.getByText('80% positief · 100 beoordelingen')).toBeVisible()
    fireEvent.change(screen.getByRole('spinbutton',{name:'Steam AppID'}),{target:{value:'42'}})
    fireEvent.click(screen.getByRole('button',{name:'AppID gebruiken'}))
    expect(await screen.findByText('Gecorrigeerd spel')).toBeVisible()
    await waitFor(()=>expect(api.steamInfo).toHaveBeenLastCalledWith('spot-1',42))
  })

  it('verbergt Steam wanneer er geen sleutel is ingesteld',async()=>{
    vi.mocked(api.metadataInstellingen).mockResolvedValue({aan:true,taal:'nl-NL',sleutelIngesteld:false,steamSleutelIngesteld:false})
    const client=new QueryClient({defaultOptions:{queries:{retry:false}}})
    const {container}=render(<QueryClientProvider client={client}><Steam id="spot-1" /></QueryClientProvider>)
    await waitFor(()=>expect(api.metadataInstellingen).toHaveBeenCalled())
    expect(container).toBeEmptyDOMElement()
    expect(api.steamInfo).not.toHaveBeenCalled()
  })
})
