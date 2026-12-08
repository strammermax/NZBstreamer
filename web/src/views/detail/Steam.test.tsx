import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api/client'
import Steam from './Steam'

const mocks=vi.hoisted(()=>({instellingen:vi.fn(),info:vi.fn(),save:vi.fn()}))
vi.mock('@/api/client',async importOriginal=>{const echt=await importOriginal<typeof import('@/api/client')>();return{...echt,api:{...echt.api,steamSleutel:mocks.instellingen,steamSleutelOpslaan:mocks.save,steamInfo:mocks.info}}})

describe('Steam bij een spelspot',()=>{
  beforeEach(()=>vi.clearAllMocks())
  it('toont beoordelingen en laat een appid handmatig corrigeren',async()=>{
    vi.mocked(api.steamSleutel).mockResolvedValue({ingesteld:true})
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

  it('vraagt om de persoonlijke sleutel als die nog niet is ingesteld',async()=>{
    vi.mocked(api.steamSleutel).mockResolvedValue({ingesteld:false})
    vi.mocked(api.steamSleutelOpslaan).mockResolvedValue(undefined)
    const client=new QueryClient({defaultOptions:{queries:{retry:false}}})
    render(<QueryClientProvider client={client}><Steam id="spot-1" /></QueryClientProvider>)
    fireEvent.change(await screen.findByLabelText('Steam API-sleutel'),{target:{value:'eigen-sleutel'}})
    fireEvent.click(screen.getByRole('button',{name:'Opslaan'}))
    await waitFor(()=>expect(api.steamSleutelOpslaan).toHaveBeenCalledWith('eigen-sleutel'))
    expect(api.steamInfo).not.toHaveBeenCalled()
  })
})
