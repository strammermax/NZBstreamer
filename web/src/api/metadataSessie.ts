let uitgeschakeld = false

export const metadataBeschikbaar = () => !uitgeschakeld
export const metadataNietBeschikbaar = () => { uitgeschakeld = true }
