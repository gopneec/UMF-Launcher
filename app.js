const shot=document.querySelector('#shot'),info=document.querySelector('#info'), options=document.querySelectorAll('[data-page]'),modal=document.querySelector('dialog');
const notes={0:info.textContent,4:'Выбирай сборку прямо на главной странице. Лаунчер проверит файлы перед запуском и установит недостающие компоненты игры.',5:'Рисуй прямо на модели или на развёртке. Используй слои, зеркальную кисть и палитру с прозрачностью. Проекты сохраняются автоматически.',11:'Нарисуй рельеф, проложи реки и задай биомы. Добавляй пещеры, леса и свои постройки в 3D, а затем экспортируй готовый мир.'};
for (const tab of options) tab.onclick=()=>{
 options.forEach(item=>item.setAttribute('aria-pressed',String(item===tab)));
 shot.src='ui'+tab.dataset.page+'.png';shot.alt=tab.textContent;info.textContent=notes[tab.dataset.page];
 if(!matchMedia('(prefers-reduced-motion: reduce)').matches) shot.animate([{opacity:.55,transform:'translateY(6px)'},{opacity:1,transform:'none'}],{duration:200});
};
document.querySelector('#enlarge').onclick=()=>{const image=modal.querySelector('img');image.src=shot.src;image.alt=shot.alt;modal.showModal()};
modal.onclick=()=>modal.close();
